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
    /// Controller for ShopScene (Complete Mock IAP Crystal Shop — No Real Payment).
    /// Extends the existing ShopSceneController with 5 category tabs:
    /// 1. Crystal (existing 5 Crystal Bundle Mock IAP packs UNCHANGED + Purchase History)
    /// 2. Resource Exchange (6 Gold & Soul packs via CrystalShopManager)
    /// 3. Starter Pack (one-time Mock IAP Starter Pack)
    /// 4. Monster Skins (cosmetic-only skins with preview icon+tint, Buy/Equip/Unequip)
    /// 5. Resource Boosters (4 Gold/Soul 2x boosters with live HH:MM:SS countdown timers)
    ///
    /// Reuses existing CrystalManager, CurrencyManager, CrystalTransactionManager,
    /// CrystalShopManager, PlayerDatabaseManager, SaveManager, DreamDungeonUITheme,
    /// and DreamDungeonUIAssetDatabase without duplicating any system.
    /// </summary>
    public sealed class ShopSceneController : MonoBehaviour
    {
        private enum PendingPurchaseKind
        {
            None = 0,
            CrystalBundle = 1,
            ResourceExchange = 2,
            StarterPack = 3,
            MonsterSkin = 4,
            ResourceBooster = 5
        }

        private sealed class TabButtonRefs
        {
            public CrystalShopCategory Category;
            public Button Button;
            public Image Background;
            public Image TopIndicator;
            public TextMeshProUGUI Label;
        }

        private sealed class BoosterTimerBinding
        {
            public ResourceBoosterType BoosterType;
            public TextMeshProUGUI TimerText;
            public TextMeshProUGUI ActionButtonLabel;
            public bool LastKnownActive;
        }

        private RectTransform safeAreaRoot;
        private ScrollRect mainScrollRect;

        // Header Currency Displays (Crystal, Gold, Soul)
        private TextMeshProUGUI crystalBalanceText;
        private TextMeshProUGUI goldBalanceText;
        private TextMeshProUGUI soulBalanceText;
        private TextMeshProUGUI sectionTitleText;
        private TextMeshProUGUI sectionSubtitleText;
        private TextMeshProUGUI statusBannerText;

        // 5 Category Tabs
        private CrystalShopCategory activeTab = CrystalShopCategory.CrystalBundle;
        private readonly List<TabButtonRefs> tabButtons = new List<TabButtonRefs>();
        private readonly Dictionary<CrystalShopCategory, GameObject> tabContainers = new Dictionary<CrystalShopCategory, GameObject>();

        // Dynamic tab roots (rebuilt on state changes)
        private Transform exchangeTabContent;
        private Transform starterTabContent;
        private Transform skinsTabContent;
        private Transform boostersTabContent;

        // Live Booster Countdown Timer bindings
        private TextMeshProUGUI goldBoosterBannerText;
        private TextMeshProUGUI soulBoosterBannerText;
        private readonly List<BoosterTimerBinding> boosterTimerBindings = new List<BoosterTimerBinding>();
        private float boosterTimerRefreshAccum;

        // Interactive purchase/action buttons (disabled during processing to prevent double-click)
        private readonly List<Button> crystalBundleBuyButtons = new List<Button>();
        private readonly List<Button> dynamicActionButtons = new List<Button>();

        // Purchase History (Tab 1)
        private TextMeshProUGUI purchaseHistoryText;

        // Confirmation Popup
        private GameObject confirmPopup;
        private TextMeshProUGUI confirmTitleText;
        private TextMeshProUGUI confirmBodyText;
        private Button confirmButton;
        private Button cancelButton;

        private PendingPurchaseKind pendingKind = PendingPurchaseKind.None;
        private CrystalProductDefinition pendingCrystalProduct;
        private ResourceExchangePackData pendingExchangePack;
        private StarterPackDefinition pendingStarterPack;
        private MonsterSkinDefinition pendingSkin;
        private ResourceBoosterDefinition pendingBooster;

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
            SelectTab(CrystalShopCategory.CrystalBundle, playSfx: false);
            RefreshAllDisplays();
        }

        private void Update()
        {
            boosterTimerRefreshAccum += Time.unscaledDeltaTime;
            if (boosterTimerRefreshAccum >= 0.25f)
            {
                boosterTimerRefreshAccum = 0f;
                UpdateLiveBoosterTimers();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void EnsureExistingManagersPresent()
        {
            // Never create a new Player Session or duplicate CurrencyManager;
            // only ensure companion managers exist if ShopScene is launched directly in Editor.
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

            if (CrystalShopManager.Instance == null)
            {
                CrystalShopManager.EnsureInstance();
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
            if (CrystalShopManager.Instance != null)
            {
                CrystalShopManager.Instance.OnStateChanged -= HandleCrystalShopStateChanged;
                CrystalShopManager.Instance.OnStateChanged += HandleCrystalShopStateChanged;
                CrystalShopManager.Instance.OnEquippedSkinChanged -= HandleEquippedSkinChanged;
                CrystalShopManager.Instance.OnEquippedSkinChanged += HandleEquippedSkinChanged;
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
            if (CrystalShopManager.Instance != null)
            {
                CrystalShopManager.Instance.OnStateChanged -= HandleCrystalShopStateChanged;
                CrystalShopManager.Instance.OnEquippedSkinChanged -= HandleEquippedSkinChanged;
            }
        }

        private void HandleCrystalBalanceChanged(int _) => RefreshAllDisplays();
        private void HandleCurrencyChanged(int _, int __, int ___) => RefreshAllDisplays();
        private void HandlePlayerDataUpdated(PlayerDataModel _) => RefreshAllDisplays();
        private void HandleCrystalShopStateChanged() => RefreshAllDisplays();
        private void HandleEquippedSkinChanged(string _, string __) => RefreshAllDisplays();

        private void OnBackClicked()
        {
            if (isSubmitting) return;
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            // Return to MainMenu preserving existing Player Session & balances
            SceneLoader.Load("MainMenu");
        }

        // =====================================================================
        // TAB SWITCHING
        // =====================================================================

        public void SelectTab(CrystalShopCategory category, bool playSfx = true)
        {
            if (isSubmitting) return;
            if (playSfx && activeTab != category)
            {
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            }

            activeTab = category;

            foreach (var kvp in tabContainers)
            {
                if (kvp.Value != null)
                {
                    kvp.Value.SetActive(kvp.Key == activeTab);
                }
            }

            UpdateTabVisuals();
            UpdateSectionHeaderForActiveTab();

            if (mainScrollRect != null)
            {
                mainScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void UpdateTabVisuals()
        {
            var theme = UIThemeManager.Theme;
            Color activeBg = new Color(0.28f, 0.16f, 0.48f, 1f);
            Color idleBg = new Color(0.10f, 0.08f, 0.19f, 0.96f);
            Color activeIndicator = new Color(0.95f, 0.76f, 0.26f, 1f);
            Color idleIndicator = new Color(0.24f, 0.18f, 0.40f, 0.60f);

            for (int i = 0; i < tabButtons.Count; i++)
            {
                TabButtonRefs t = tabButtons[i];
                bool selected = t.Category == activeTab;
                if (t.Background != null) t.Background.color = selected ? activeBg : idleBg;
                if (t.TopIndicator != null) t.TopIndicator.color = selected ? activeIndicator : idleIndicator;
                if (t.Label != null) t.Label.color = selected ? theme.primaryText : new Color(0.76f, 0.78f, 0.88f, 1f);
            }
        }

        private void UpdateSectionHeaderForActiveTab()
        {
            var theme = UIThemeManager.Theme;
            if (sectionTitleText == null || sectionSubtitleText == null) return;

            switch (activeTab)
            {
                case CrystalShopCategory.CrystalBundle:
                    sectionTitleText.text = "PREMIUM CRYSTALS";
                    sectionTitleText.color = theme.premiumCurrency;
                    sectionSubtitleText.text = "Mock IAP Crystal Bundles — No Real Payment";
                    break;
                case CrystalShopCategory.ResourceExchange:
                    sectionTitleText.text = "RESOURCE EXCHANGE";
                    sectionTitleText.color = new Color(1.00f, 0.84f, 0.36f, 1f);
                    sectionSubtitleText.text = "Exchange Crystals for Gold & Soul instantly";
                    break;
                case CrystalShopCategory.StarterPack:
                    sectionTitleText.text = "STARTER PACK";
                    sectionTitleText.color = new Color(1.00f, 0.66f, 0.26f, 1f);
                    sectionSubtitleText.text = "One-Time Mock IAP New Player Bundle";
                    break;
                case CrystalShopCategory.MonsterSkins:
                    sectionTitleText.text = "MONSTER SKINS";
                    sectionTitleText.color = new Color(0.78f, 0.56f, 1.00f, 1f);
                    sectionSubtitleText.text = "Cosmetic Only — Zero Combat Stat Changes";
                    break;
                case CrystalShopCategory.ResourceBoosters:
                    sectionTitleText.text = "RESOURCE BOOSTERS";
                    sectionTitleText.color = new Color(0.46f, 0.88f, 1.00f, 1f);
                    sectionSubtitleText.text = "2x Gold & 2x Soul Raid Rewards (Duration Stacks)";
                    break;
            }
        }

        // =====================================================================
        // CONFIRMATION POPUP FLOWS (ALL 5 SYSTEMS)
        // =====================================================================

        private void ClearPendingPurchase()
        {
            pendingKind = PendingPurchaseKind.None;
            pendingCrystalProduct = null;
            pendingExchangePack = null;
            pendingStarterPack = null;
            pendingSkin = null;
            pendingBooster = null;
        }

        private bool IsBusyProcessing()
        {
            if (isSubmitting) return true;
            if (CrystalTransactionManager.Instance != null && CrystalTransactionManager.Instance.IsProcessingPurchase) return true;
            if (CrystalShopManager.Instance != null && CrystalShopManager.Instance.IsProcessingPurchase) return true;
            return false;
        }

        private void OpenConfirmPopup(string title, string body)
        {
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Popup_Open);
            if (confirmTitleText != null) confirmTitleText.text = title;
            if (confirmBodyText != null) confirmBodyText.text = body;
            if (confirmButton != null) confirmButton.interactable = true;
            if (cancelButton != null) cancelButton.interactable = true;
            if (confirmPopup != null)
            {
                confirmPopup.SetActive(true);
                confirmPopup.transform.SetAsLastSibling();
            }
        }

        // Tab 1: Existing Crystal Bundle (UNCHANGED behavior)
        private void OnBuyPackageClicked(CrystalProductDefinition product)
        {
            if (product == null || IsBusyProcessing()) return;

            ClearPendingPurchase();
            pendingKind = PendingPurchaseKind.CrystalBundle;
            pendingCrystalProduct = product;

            string bonusLine = !string.IsNullOrWhiteSpace(product.bonusLabel)
                ? $"\n<color=#FFD76A>({product.bonusLabel})</color>"
                : string.Empty;

            string body =
                $"<b>{product.displayName}</b>{bonusLine}\n\n" +
                $"<color=#C47CFF>+{product.crystalAmount:N0} Crystals</color>   •   <color=#FFD76A>{product.displayPrice}</color>\n\n" +
                "<color=#AEB3C9>DEMO SHOP: Fake Purchase — No real payment will be charged.</color>";

            OpenConfirmPopup("CONFIRM DEMO PURCHASE", body);
        }

        // Tab 2: Resource Exchange
        private void OnBuyExchangeClicked(ResourceExchangePackData pack)
        {
            if (pack == null || IsBusyProcessing()) return;

            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (!shop.ValidateResourceExchange(pack.productId, out _, out string err))
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
                ShowResultPopup(false, err);
                return;
            }

            ClearPendingPurchase();
            pendingKind = PendingPurchaseKind.ResourceExchange;
            pendingExchangePack = pack;

            string rewardColor = pack.resourceType == ResourceExchangeType.Gold ? "#FFD76A" : "#70D6FF";
            string resourceName = pack.resourceType == ResourceExchangeType.Gold ? "Gold" : "Soul";
            string body =
                $"<b>{pack.displayName}</b>\n\n" +
                $"Spend: <color=#C47CFF>{pack.crystalCost:N0} Crystals</color>\n" +
                $"Receive: <color={rewardColor}>+{pack.rewardAmount:N0} {resourceName}</color>\n\n" +
                "<color=#AEB3C9>Resources will be credited immediately to your account.</color>";

            OpenConfirmPopup("CONFIRM EXCHANGE", body);
        }

        // Tab 3: Starter Pack (One-Time Mock IAP)
        private void OnBuyStarterPackClicked(StarterPackDefinition pack)
        {
            if (pack == null || IsBusyProcessing()) return;

            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (!shop.ValidateStarterPackPurchase(true, out _, out string err))
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
                ShowResultPopup(false, err);
                return;
            }

            ClearPendingPurchase();
            pendingKind = PendingPurchaseKind.StarterPack;
            pendingStarterPack = pack;

            string skinLine = !string.IsNullOrWhiteSpace(pack.bonusSkinName)
                ? $"\n• <color=#FF9E66>{pack.bonusSkinName} (Cosmetic)</color>"
                : string.Empty;

            string body =
                $"<b>{pack.displayName}</b>  •  <color=#FFD76A>{pack.displayPrice}</color>\n\n" +
                $"• <color=#C47CFF>+{pack.crystalReward:N0} Crystals</color>\n" +
                $"• <color=#FFD76A>+{pack.goldReward:N0} Gold</color>\n" +
                $"• <color=#70D6FF>+{pack.soulReward:N0} Soul</color>{skinLine}\n\n" +
                "<color=#AEB3C9>One-time Mock IAP purchase — No real payment will be charged.</color>";

            OpenConfirmPopup("CONFIRM STARTER PACK", body);
        }

        // Tab 4: Monster Skins (Cosmetic Only)
        private void OnBuySkinClicked(MonsterSkinDefinition skin)
        {
            if (skin == null || IsBusyProcessing()) return;

            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (!shop.ValidateSkinPurchase(skin.skinId, out _, out string err))
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
                ShowResultPopup(false, err);
                return;
            }

            ClearPendingPurchase();
            pendingKind = PendingPurchaseKind.MonsterSkin;
            pendingSkin = skin;

            string body =
                $"<b>{skin.displayName}</b>\n" +
                $"<color=#D6A8FF>{skin.GetCategoryDisplayLabel()}</color>\n\n" +
                $"Cost: <color=#C47CFF>{skin.crystalCost:N0} Crystals</color>\n\n" +
                "<color=#AEB3C9>Cosmetic visual skin only. Does not modify HP, ATK, DEF, or Speed.</color>";

            OpenConfirmPopup("CONFIRM SKIN PURCHASE", body);
        }

        private void OnEquipSkinClicked(MonsterSkinDefinition skin)
        {
            if (skin == null || IsBusyProcessing()) return;
            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (shop.TryEquipSkin(skin.skinId, out string err))
            {
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Confirm);
                SetStatus($"<color=#66F088>Equipped {skin.displayName}!</color>");
                RefreshAllDisplays();
            }
            else
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
                ShowResultPopup(false, err);
            }
        }

        private void OnUnequipSkinClicked(MonsterSkinDefinition skin)
        {
            if (skin == null || IsBusyProcessing()) return;
            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (shop.TryUnequipSkin(skin.targetUnitId, out string err))
            {
                AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
                SetStatus($"<color=#AEB3C9>Unequipped {skin.displayName}.</color>");
                RefreshAllDisplays();
            }
            else
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
            }
        }

        // Tab 5: Resource Boosters
        private void OnBuyBoosterClicked(ResourceBoosterDefinition booster)
        {
            if (booster == null || IsBusyProcessing()) return;

            CrystalShopManager shop = CrystalShopManager.EnsureInstance();
            if (!shop.ValidateBoosterPurchase(booster.productId, out _, out string err))
            {
                AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                SetStatus($"<color=#FF7777>{err}</color>");
                ShowResultPopup(false, err);
                return;
            }

            ClearPendingPurchase();
            pendingKind = PendingPurchaseKind.ResourceBooster;
            pendingBooster = booster;

            bool isActive = shop.IsBoosterActive(booster.boosterType);
            string actionWord = isActive ? "Extend active booster by" : "Activate for";
            string activeNote = isActive
                ? $"\n<color=#66F088>Currently Active ({shop.FormatRemainingBoosterTime(booster.boosterType)}) — Duration will extend!</color>"
                : string.Empty;

            string body =
                $"<b>{booster.displayName}</b>\n\n" +
                $"Cost: <color=#C47CFF>{booster.crystalCost:N0} Crystals</color>\n" +
                $"{actionWord}: <color=#FFD76A>{booster.durationLabel}</color>{activeNote}\n\n" +
                "<color=#AEB3C9>Applies 2x multiplier to Raid rewards while active.</color>";

            OpenConfirmPopup(isActive ? "CONFIRM EXTEND BOOSTER" : "CONFIRM BOOSTER", body);
        }

        private void OnCancelConfirmClicked()
        {
            if (isSubmitting) return;
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Cancel);
            ClearPendingPurchase();
            if (confirmPopup != null) confirmPopup.SetActive(false);
            SetStatus("Purchase cancelled.");
        }

        private async void OnConfirmPurchaseClicked()
        {
            if (isSubmitting || pendingKind == PendingPurchaseKind.None) return;

            PendingPurchaseKind kind = pendingKind;
            CrystalProductDefinition crystalProd = pendingCrystalProduct;
            ResourceExchangePackData exchangePack = pendingExchangePack;
            StarterPackDefinition starterPack = pendingStarterPack;
            MonsterSkinDefinition skinDef = pendingSkin;
            ResourceBoosterDefinition boosterDef = pendingBooster;
            ClearPendingPurchase();

            AudioManager.Instance?.PlayUISFX(AudioId.UI_Confirm);
            isSubmitting = true;
            SetButtonsInteractable(false);
            if (confirmButton != null) confirmButton.interactable = false;
            if (cancelButton != null) cancelButton.interactable = false;

            try
            {
                if (kind == PendingPurchaseKind.CrystalBundle)
                {
                    if (CrystalTransactionManager.Instance == null || crystalProd == null)
                    {
                        if (confirmPopup != null) confirmPopup.SetActive(false);
                        AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                        ShowResultPopup(false, "CrystalTransactionManager is unavailable.");
                        return;
                    }

                    SetStatus($"Processing demo purchase ({crystalProd.displayName})...");
                    PurchaseTransactionResult result = await CrystalTransactionManager.Instance.ProcessFakePurchaseAsync(
                        crystalProd.productId,
                        confirmedByUser: true);

                    if (confirmPopup != null) confirmPopup.SetActive(false);
                    RefreshAllDisplays();

                    if (result.Success)
                    {
                        AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Success);
                        SetStatus($"<color=#66F088>Added +{crystalProd.crystalAmount:N0} Crystals!</color>");
                        ShowResultPopup(true, result.Message);
                    }
                    else
                    {
                        AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                        SetStatus($"<color=#FF7777>{result.Message}</color>");
                        ShowResultPopup(false, result.Message);
                    }
                }
                else
                {
                    CrystalShopManager shop = CrystalShopManager.EnsureInstance();
                    CrystalShopPurchaseResult shopResult = default;

                    switch (kind)
                    {
                        case PendingPurchaseKind.ResourceExchange:
                            SetStatus($"Exchanging Crystals for {exchangePack.displayName}...");
                            shopResult = await shop.TryPurchaseResourceExchangeAsync(exchangePack.productId);
                            break;
                        case PendingPurchaseKind.StarterPack:
                            SetStatus("Processing Starter Pack (Mock IAP)...");
                            shopResult = await shop.TryPurchaseStarterPackAsync(confirmedByUser: true);
                            break;
                        case PendingPurchaseKind.MonsterSkin:
                            SetStatus($"Unlocking {skinDef.displayName}...");
                            shopResult = await shop.TryPurchaseSkinAsync(skinDef.skinId);
                            break;
                        case PendingPurchaseKind.ResourceBooster:
                            SetStatus($"Activating {boosterDef.displayName}...");
                            shopResult = await shop.TryPurchaseBoosterAsync(boosterDef.productId);
                            break;
                    }

                    if (confirmPopup != null) confirmPopup.SetActive(false);
                    RefreshAllDisplays();

                    if (shopResult.Success)
                    {
                        AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Success);
                        SetStatus($"<color=#66F088>{shopResult.Message}</color>");
                        ShowResultPopup(true, shopResult.Message);
                    }
                    else
                    {
                        AudioManager.Instance?.PlaySFX(AudioId.Shop_Purchase_Failed);
                        SetStatus($"<color=#FF7777>{shopResult.Message}</color>");
                        ShowResultPopup(false, shopResult.Message);
                    }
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
                int currentGold = GetCurrentGoldBalance();
                int currentSoul = GetCurrentSoulBalance();
                resultPopupMessageText.text =
                    $"{message}\n\n" +
                    $"<color=#C47CFF>Crystal: {currentCrystals:N0}</color>   •   " +
                    $"<color=#FFD76A>Gold: {currentGold:N0}</color>   •   " +
                    $"<color=#70D6FF>Soul: {currentSoul:N0}</color>";
                resultPopupMessageText.color = success ? theme.normalText : new Color(1f, 0.60f, 0.60f);
            }
            resultPopup.SetActive(true);
            resultPopup.transform.SetAsLastSibling();
        }

        private void SetButtonsInteractable(bool interactable)
        {
            for (int i = 0; i < crystalBundleBuyButtons.Count; i++)
            {
                if (crystalBundleBuyButtons[i] != null) crystalBundleBuyButtons[i].interactable = interactable;
            }
            for (int i = 0; i < dynamicActionButtons.Count; i++)
            {
                if (dynamicActionButtons[i] != null) dynamicActionButtons[i].interactable = interactable;
            }
            for (int i = 0; i < tabButtons.Count; i++)
            {
                if (tabButtons[i]?.Button != null) tabButtons[i].Button.interactable = interactable;
            }
        }

        private void SetStatus(string msg)
        {
            if (statusBannerText != null) statusBannerText.text = msg;
        }

        // =====================================================================
        // BALANCE HELPERS (CRYSTAL, GOLD, SOUL)
        // =====================================================================

        private int GetCurrentCrystalBalance()
        {
            if (CrystalShopManager.Instance != null)
            {
                return Mathf.Max(0, CrystalShopManager.Instance.GetCurrentCrystalBalance());
            }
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
            if (CrystalShopManager.Instance != null)
            {
                return Mathf.Max(0, CrystalShopManager.Instance.GetCurrentGoldBalance());
            }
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

        private int GetCurrentSoulBalance()
        {
            if (CrystalShopManager.Instance != null)
            {
                return Mathf.Max(0, CrystalShopManager.Instance.GetCurrentSoulBalance());
            }
            if (CurrencyManager.Instance != null)
            {
                return Mathf.Max(0, CurrencyManager.Instance.Soul);
            }
            return 0;
        }

        // =====================================================================
        // REFRESH ALL DISPLAYS
        // =====================================================================

        private void RefreshAllDisplays()
        {
            if (crystalBalanceText != null)
                crystalBalanceText.text = GetCurrentCrystalBalance().ToString("N0");

            if (goldBalanceText != null)
                goldBalanceText.text = GetCurrentGoldBalance().ToString("N0");

            if (soulBalanceText != null)
                soulBalanceText.text = GetCurrentSoulBalance().ToString("N0");

            RefreshPurchaseHistory();
            RebuildDynamicTabs();
            UpdateLiveBoosterTimers();

            if (isSubmitting)
            {
                SetButtonsInteractable(false);
            }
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
                string packName;
                if (prod != null)
                {
                    packName = prod.displayName;
                }
                else if (string.Equals(rec.productId, CrystalShopManager.StarterPackProductId, StringComparison.OrdinalIgnoreCase))
                {
                    packName = "Starter Pack (Mock IAP)";
                }
                else
                {
                    packName = rec.productId;
                }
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

        private void RebuildDynamicTabs()
        {
            var theme = UIThemeManager.Theme;
            var assets = UIThemeManager.Assets;
            CrystalShopManager shop = CrystalShopManager.EnsureInstance();

            dynamicActionButtons.Clear();
            boosterTimerBindings.Clear();

            RebuildResourceExchangeTab(theme, assets, shop);
            RebuildStarterPackTab(theme, assets, shop);
            RebuildMonsterSkinsTab(theme, assets, shop);
            RebuildResourceBoostersTab(theme, assets, shop);
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
        }

        private void UpdateLiveBoosterTimers()
        {
            CrystalShopManager shop = CrystalShopManager.Instance;
            if (shop == null) return;

            bool goldActive = shop.IsGoldBoosterActive;
            bool soulActive = shop.IsSoulBoosterActive;

            if (goldBoosterBannerText != null)
            {
                goldBoosterBannerText.text = goldActive
                    ? $"<color=#66F088>ACTIVE</color>  2x Gold  •  <color=#FFD76A>{shop.FormatRemainingBoosterTime(ResourceBoosterType.Gold2x)}</color>"
                    : "<color=#AEB3C9>2x Gold Booster: Inactive</color>";
            }

            if (soulBoosterBannerText != null)
            {
                soulBoosterBannerText.text = soulActive
                    ? $"<color=#66F088>ACTIVE</color>  2x Soul  •  <color=#70D6FF>{shop.FormatRemainingBoosterTime(ResourceBoosterType.Soul2x)}</color>"
                    : "<color=#AEB3C9>2x Soul Booster: Inactive</color>";
            }

            for (int i = 0; i < boosterTimerBindings.Count; i++)
            {
                BoosterTimerBinding binding = boosterTimerBindings[i];
                if (binding == null) continue;
                bool active = shop.IsBoosterActive(binding.BoosterType);
                if (binding.TimerText != null)
                {
                    binding.TimerText.text = active
                        ? $"<color=#66F088>ACTIVE • {shop.FormatRemainingBoosterTime(binding.BoosterType)}</color>"
                        : "<color=#AEB3C9>Inactive</color>";
                }
                if (binding.ActionButtonLabel != null && binding.LastKnownActive != active)
                {
                    binding.ActionButtonLabel.text = active ? "EXTEND" : "BUY";
                }
                binding.LastKnownActive = active;
            }
        }

        // =====================================================================
        // BUILD UI ROOT & STRUCTURE
        // =====================================================================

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
            UIStyleHelper.Stretch(root, 20f, 16f, 20f, 16f);
            VerticalLayoutGroup rootVlg = root.GetComponent<VerticalLayoutGroup>();
            rootVlg.spacing = 12f;
            rootVlg.childAlignment = TextAnchor.UpperCenter;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            // ================= 1. HEADER (CRYSTAL + GOLD + SOUL) =================
            BuildHeader(root.transform, theme, assets);

            // ================= 2. FIVE CATEGORY TABS =================
            BuildCategoryTabBar(root.transform, theme);

            // ================= 3. SECTION TITLE & STATUS BANNER =================
            BuildShopTitleSection(root.transform, theme);

            // ================= 4. SCROLLABLE CONTENT =================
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
            scVlg.spacing = 12f;
            scVlg.padding = new RectOffset(4, 4, 4, 16);
            scVlg.childControlWidth = true;
            scVlg.childControlHeight = true;
            scVlg.childForceExpandWidth = true;
            scVlg.childForceExpandHeight = false;

            ContentSizeFitter csf = scrollContent.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            mainScrollRect = scrollObj.GetComponent<ScrollRect>();
            mainScrollRect.viewport = viewport.GetComponent<RectTransform>();
            mainScrollRect.content = scRt;
            mainScrollRect.horizontal = false;
            mainScrollRect.vertical = true;
            mainScrollRect.movementType = ScrollRect.MovementType.Elastic;
            mainScrollRect.scrollSensitivity = 30f;

            // --- TAB 1 CONTAINER: CRYSTAL BUNDLE (UNCHANGED) + PURCHASE HISTORY ---
            GameObject crystalTab = CreateTabContentContainer(scrollContent.transform, "Tab_CrystalBundle", CrystalShopCategory.CrystalBundle);
            BuildCrystalPackages(crystalTab.transform, theme, assets);
            BuildPurchaseHistorySection(crystalTab.transform, theme);

            // --- TAB 2 CONTAINER: RESOURCE EXCHANGE ---
            GameObject exchangeTab = CreateTabContentContainer(scrollContent.transform, "Tab_ResourceExchange", CrystalShopCategory.ResourceExchange);
            exchangeTabContent = exchangeTab.transform;

            // --- TAB 3 CONTAINER: STARTER PACK ---
            GameObject starterTab = CreateTabContentContainer(scrollContent.transform, "Tab_StarterPack", CrystalShopCategory.StarterPack);
            starterTabContent = starterTab.transform;

            // --- TAB 4 CONTAINER: MONSTER SKINS ---
            GameObject skinsTab = CreateTabContentContainer(scrollContent.transform, "Tab_MonsterSkins", CrystalShopCategory.MonsterSkins);
            skinsTabContent = skinsTab.transform;

            // --- TAB 5 CONTAINER: RESOURCE BOOSTERS ---
            GameObject boostersTab = CreateTabContentContainer(scrollContent.transform, "Tab_ResourceBoosters", CrystalShopCategory.ResourceBoosters);
            boostersTabContent = boostersTab.transform;

            // ================= 5. FOOTER =================
            BuildFooter(root.transform, theme);

            // ================= POPUPS =================
            BuildConfirmationPopup(safeAreaRoot, theme);
            BuildResultPopup(safeAreaRoot, theme, assets);
        }

        private GameObject CreateTabContentContainer(Transform parent, string name, CrystalShopCategory category)
        {
            GameObject container = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            container.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = container.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            tabContainers[category] = container;
            return container;
        }

        // =====================================================================
        // HEADER (BACK + TITLE + CRYSTAL / GOLD / SOUL PILLS)
        // =====================================================================

        private void BuildHeader(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            GameObject headerCard = new GameObject("ShopHeader", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            headerCard.transform.SetParent(parent, false);
            LayoutElement headerLe = headerCard.GetComponent<LayoutElement>();
            headerLe.minHeight = 180f;
            headerLe.preferredHeight = 180f;
            headerCard.GetComponent<Image>().color = new Color(0.085f, 0.065f, 0.175f, 0.98f);

            CreateAccentLine(headerCard.transform, "HeaderBottomLine", new Vector2(0f, 0f), new Vector2(1f, 0f), 3f, new Color(0.84f, 0.64f, 0.24f, 0.85f));
            CreateAccentLine(headerCard.transform, "HeaderTopLine", new Vector2(0f, 1f), new Vector2(1f, 1f), 3f, new Color(0.56f, 0.30f, 0.86f, 0.85f));

            // Top Row: Back Button (Left) + SHOP Title (Center)
            GameObject topRow = new GameObject("HeaderTopRow", typeof(RectTransform));
            topRow.transform.SetParent(headerCard.transform, false);
            RectTransform topRt = topRow.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.03f, 0.52f);
            topRt.anchorMax = new Vector2(0.97f, 0.94f);
            topRt.offsetMin = Vector2.zero;
            topRt.offsetMax = Vector2.zero;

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

            GameObject titleHolder = new GameObject("ShopTitleText", typeof(RectTransform));
            titleHolder.transform.SetParent(topRow.transform, false);
            RectTransform titleRt = titleHolder.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.25f, 0f);
            titleRt.anchorMax = new Vector2(0.75f, 1f);
            titleRt.offsetMin = Vector2.zero;
            titleRt.offsetMax = Vector2.zero;
            TextMeshProUGUI shopTitleTmp = UIStyleHelper.CreateTmp(titleHolder.transform, "Txt", "CRYSTAL SHOP", 40, theme.primaryText, TextAlignmentOptions.Center);
            shopTitleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Bottom Row: Crystal, Gold, and Soul Pill Counters
            GameObject curRow = new GameObject("CurrencyRow", typeof(RectTransform));
            curRow.transform.SetParent(headerCard.transform, false);
            RectTransform curRt = curRow.GetComponent<RectTransform>();
            curRt.anchorMin = new Vector2(0.03f, 0.08f);
            curRt.anchorMax = new Vector2(0.97f, 0.48f);
            curRt.offsetMin = Vector2.zero;
            curRt.offsetMax = Vector2.zero;

            crystalBalanceText = CreateCleanCurrencyPill(
                curRow.transform,
                "CrystalPill",
                new Vector2(0.00f, 0f),
                new Vector2(0.32f, 1f),
                assets != null ? assets.iconGemPurple : null,
                new Color(0.18f, 0.11f, 0.30f, 0.96f),
                new Color(0.68f, 0.40f, 0.98f, 0.90f),
                "CRYSTAL",
                theme.premiumCurrency);

            goldBalanceText = CreateCleanCurrencyPill(
                curRow.transform,
                "GoldPill",
                new Vector2(0.34f, 0f),
                new Vector2(0.66f, 1f),
                assets != null ? assets.iconGemGold : null,
                new Color(0.22f, 0.16f, 0.08f, 0.96f),
                new Color(0.88f, 0.68f, 0.24f, 0.90f),
                "GOLD",
                theme.primaryText);

            soulBalanceText = CreateCleanCurrencyPill(
                curRow.transform,
                "SoulPill",
                new Vector2(0.68f, 0f),
                new Vector2(1.00f, 1f),
                assets != null ? assets.iconGemBlue : null,
                new Color(0.08f, 0.16f, 0.26f, 0.96f),
                new Color(0.36f, 0.78f, 1.00f, 0.90f),
                "SOUL",
                new Color(0.56f, 0.88f, 1.00f, 1f));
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

            GameObject strip = new GameObject("Accent", typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(pill.transform, false);
            RectTransform sRt = strip.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(0f, 1f);
            sRt.pivot = new Vector2(0f, 0.5f);
            sRt.sizeDelta = new Vector2(5f, 0f);
            strip.GetComponent<Image>().color = accentColor;

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(pill.transform, false);
            RectTransform iRt = iconObj.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0.05f, 0.16f);
            iRt.anchorMax = new Vector2(0.24f, 0.84f);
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

            GameObject capObj = new GameObject("Caption", typeof(RectTransform));
            capObj.transform.SetParent(pill.transform, false);
            RectTransform cRt = capObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.26f, 0.56f);
            cRt.anchorMax = new Vector2(0.96f, 0.94f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;
            TextMeshProUGUI capTmp = UIStyleHelper.CreateTmp(capObj.transform, "Txt", caption, 12, new Color(0.75f, 0.77f, 0.86f, 1f), TextAlignmentOptions.Left, FontStyles.Bold);
            capTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject valObj = new GameObject("Value", typeof(RectTransform));
            valObj.transform.SetParent(pill.transform, false);
            RectTransform vRt = valObj.GetComponent<RectTransform>();
            vRt.anchorMin = new Vector2(0.26f, 0.06f);
            vRt.anchorMax = new Vector2(0.96f, 0.62f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;
            TextMeshProUGUI valTmp = UIStyleHelper.CreateTmp(valObj.transform, "Txt", "0", 23, valueColor, TextAlignmentOptions.Left, FontStyles.Bold);
            valTmp.textWrappingMode = TextWrappingModes.NoWrap;
            return valTmp;
        }

        // =====================================================================
        // FIVE CATEGORY TAB BAR
        // =====================================================================

        private void BuildCategoryTabBar(Transform parent, DreamDungeonUITheme theme)
        {
            tabButtons.Clear();

            GameObject bar = new GameObject("CategoryTabBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bar.transform.SetParent(parent, false);
            LayoutElement barLe = bar.GetComponent<LayoutElement>();
            barLe.minHeight = 68f;
            barLe.preferredHeight = 68f;
            bar.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.13f, 0.98f);

            HorizontalLayoutGroup hlg = bar.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 6, 6);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            CreateCategoryTabButton(bar.transform, CrystalShopCategory.CrystalBundle, "CRYSTAL", theme);
            CreateCategoryTabButton(bar.transform, CrystalShopCategory.ResourceExchange, "EXCHANGE", theme);
            CreateCategoryTabButton(bar.transform, CrystalShopCategory.StarterPack, "STARTER", theme);
            CreateCategoryTabButton(bar.transform, CrystalShopCategory.MonsterSkins, "SKINS", theme);
            CreateCategoryTabButton(bar.transform, CrystalShopCategory.ResourceBoosters, "BOOSTERS", theme);
        }

        private void CreateCategoryTabButton(Transform parent, CrystalShopCategory category, string label, DreamDungeonUITheme theme)
        {
            GameObject tabGo = new GameObject($"TabBtn_{category}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            tabGo.transform.SetParent(parent, false);
            Image bg = tabGo.GetComponent<Image>();
            bg.color = new Color(0.10f, 0.08f, 0.19f, 0.96f);

            Button btn = tabGo.GetComponent<Button>();
            btn.targetGraphic = bg;
            CrystalShopCategory captured = category;
            btn.onClick.AddListener(() => SelectTab(captured, playSfx: true));

            GameObject topInd = new GameObject("TopIndicator", typeof(RectTransform), typeof(Image));
            topInd.transform.SetParent(tabGo.transform, false);
            RectTransform indRt = topInd.GetComponent<RectTransform>();
            indRt.anchorMin = new Vector2(0f, 1f);
            indRt.anchorMax = new Vector2(1f, 1f);
            indRt.pivot = new Vector2(0.5f, 1f);
            indRt.sizeDelta = new Vector2(0f, 4f);
            Image indImg = topInd.GetComponent<Image>();
            indImg.raycastTarget = false;

            TextMeshProUGUI txt = UIStyleHelper.CreateTmp(tabGo.transform, "Label", label, 16, theme.normalText, TextAlignmentOptions.Center, FontStyles.Bold);
            txt.textWrappingMode = TextWrappingModes.NoWrap;

            tabButtons.Add(new TabButtonRefs
            {
                Category = category,
                Button = btn,
                Background = bg,
                TopIndicator = indImg,
                Label = txt
            });
        }

        // =====================================================================
        // SECTION HEADER & STATUS BANNER
        // =====================================================================

        private void BuildShopTitleSection(Transform parent, DreamDungeonUITheme theme)
        {
            GameObject section = new GameObject("ShopTitleSection", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            section.transform.SetParent(parent, false);
            LayoutElement secLe = section.GetComponent<LayoutElement>();
            secLe.minHeight = 96f;
            secLe.preferredHeight = 96f;
            VerticalLayoutGroup vlg = section.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 3f;
            vlg.padding = new RectOffset(8, 8, 2, 2);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            GameObject mainTitle = new GameObject("SectionTitle", typeof(RectTransform), typeof(LayoutElement));
            mainTitle.transform.SetParent(section.transform, false);
            mainTitle.GetComponent<LayoutElement>().preferredHeight = 34f;
            sectionTitleText = UIStyleHelper.CreateTmp(mainTitle.transform, "Txt", "PREMIUM CRYSTALS", 28, theme.premiumCurrency);
            sectionTitleText.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject descObj = new GameObject("SectionSubtitle", typeof(RectTransform), typeof(LayoutElement));
            descObj.transform.SetParent(section.transform, false);
            descObj.GetComponent<LayoutElement>().preferredHeight = 24f;
            sectionSubtitleText = UIStyleHelper.CreateTmp(descObj.transform, "Txt", "Mock IAP Crystal Bundles — No Real Payment", 16, theme.mutedText, TextAlignmentOptions.Center, FontStyles.Normal);

            GameObject statusObj = new GameObject("StatusBanner", typeof(RectTransform), typeof(LayoutElement));
            statusObj.transform.SetParent(section.transform, false);
            statusObj.GetComponent<LayoutElement>().preferredHeight = 26f;
            statusBannerText = UIStyleHelper.CreateTmp(statusObj.transform, "Txt", "Select a category or item below.", 15, theme.normalText, TextAlignmentOptions.Center, FontStyles.Normal);
        }

        // =====================================================================
        // TAB 1: EXISTING CRYSTAL PACKAGES (5 CARDS — UNCHANGED) + HISTORY
        // =====================================================================

        private void BuildCrystalPackages(Transform parent, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            crystalBundleBuyButtons.Clear();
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

            Color accentColor = isFeatured ? new Color(0.95f, 0.75f, 0.26f, 0.95f) : new Color(0.62f, 0.36f, 0.94f, 0.85f);
            CreateAccentLine(card.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), 2f, accentColor);
            CreateAccentLine(card.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), 2f, new Color(0.24f, 0.18f, 0.42f, 0.80f));
            CreateLeftAccentStrip(card.transform, accentColor);

            // 1. Crystal Icon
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

            // 2. Package Details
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

            // 3. Price + Buy Button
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
            crystalBundleBuyButtons.Add(buyBtn);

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

        // =====================================================================
        // TAB 2: RESOURCE EXCHANGE (6 GOLD & SOUL PACKS)
        // =====================================================================

        private void RebuildResourceExchangeTab(DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets, CrystalShopManager shop)
        {
            if (exchangeTabContent == null) return;
            ClearChildren(exchangeTabContent);

            IReadOnlyList<ResourceExchangePackData> packs = shop.GetResourceExchangePacks();
            if (packs == null || packs.Count == 0) return;

            for (int i = 0; i < packs.Count; i++)
            {
                ResourceExchangePackData pack = packs[i];
                if (pack == null) continue;
                CreateExchangeCard(exchangeTabContent, pack, theme, assets);
            }
        }

        private void CreateExchangeCard(Transform parent, ResourceExchangePackData pack, DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets)
        {
            bool isGold = pack.resourceType == ResourceExchangeType.Gold;
            Color accent = isGold ? new Color(0.95f, 0.76f, 0.24f, 0.95f) : new Color(0.36f, 0.80f, 1.00f, 0.95f);

            GameObject card = new GameObject($"Exchange_{pack.productId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(parent, false);
            LayoutElement cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 142f;
            cardLe.preferredHeight = 142f;
            card.GetComponent<Image>().color = isGold
                ? new Color(0.14f, 0.11f, 0.18f, 0.96f)
                : new Color(0.08f, 0.11f, 0.22f, 0.96f);

            CreateAccentLine(card.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), 2f, accent);
            CreateAccentLine(card.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), 2f, new Color(0.22f, 0.18f, 0.36f, 0.80f));
            CreateLeftAccentStrip(card.transform, accent);

            // Icon
            GameObject iconBg = new GameObject("IconBg", typeof(RectTransform), typeof(Image));
            iconBg.transform.SetParent(card.transform, false);
            RectTransform ibRt = iconBg.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0.03f, 0.14f);
            ibRt.anchorMax = new Vector2(0.18f, 0.86f);
            ibRt.offsetMin = Vector2.zero;
            ibRt.offsetMax = Vector2.zero;
            iconBg.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.13f, 0.85f);

            GameObject iconObj = new GameObject("ResourceIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconBg.transform, false);
            UIStyleHelper.Stretch(iconObj, 10f, 10f, 10f, 10f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite spr = pack.icon != null ? pack.icon : (assets != null ? (isGold ? assets.iconGemGold : assets.iconGemBlue) : null);
            if (spr != null)
            {
                iconImg.sprite = spr;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = accent;
            }

            // Reward Amount + Name + Description
            string currencyLabel = isGold ? "Gold" : "Soul";
            Color rewardColor = isGold ? theme.primaryText : new Color(0.56f, 0.88f, 1.00f, 1f);

            GameObject amtObj = new GameObject("RewardAmount", typeof(RectTransform));
            amtObj.transform.SetParent(card.transform, false);
            RectTransform amtRt = amtObj.GetComponent<RectTransform>();
            amtRt.anchorMin = new Vector2(0.20f, 0.56f);
            amtRt.anchorMax = new Vector2(0.65f, 0.90f);
            amtRt.offsetMin = Vector2.zero;
            amtRt.offsetMax = Vector2.zero;
            TextMeshProUGUI amtTmp = UIStyleHelper.CreateTmp(amtObj.transform, "Txt", $"+{pack.rewardAmount:N0} {currencyLabel}", 26, rewardColor, TextAlignmentOptions.Left);
            amtTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject nameObj = new GameObject("Name", typeof(RectTransform));
            nameObj.transform.SetParent(card.transform, false);
            RectTransform nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.20f, 0.30f);
            nameRt.anchorMax = new Vector2(0.65f, 0.56f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            TextMeshProUGUI nameTmp = UIStyleHelper.CreateTmp(nameObj.transform, "Txt", pack.displayName, 18, theme.normalText, TextAlignmentOptions.Left, FontStyles.Normal);
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;

            if (!string.IsNullOrWhiteSpace(pack.badgeLabel))
            {
                GameObject badgePill = new GameObject("BadgePill", typeof(RectTransform), typeof(Image));
                badgePill.transform.SetParent(card.transform, false);
                RectTransform bpRt = badgePill.GetComponent<RectTransform>();
                bpRt.anchorMin = new Vector2(0.20f, 0.08f);
                bpRt.anchorMax = new Vector2(0.46f, 0.28f);
                bpRt.offsetMin = Vector2.zero;
                bpRt.offsetMax = Vector2.zero;
                badgePill.GetComponent<Image>().color = isGold
                    ? new Color(0.40f, 0.28f, 0.08f, 0.95f)
                    : new Color(0.10f, 0.28f, 0.46f, 0.95f);

                TextMeshProUGUI bTmp = UIStyleHelper.CreateTmp(badgePill.transform, "Txt", pack.badgeLabel, 13, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
                bTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Crystal Price + Buy Button
            GameObject priceObj = new GameObject("CrystalCost", typeof(RectTransform));
            priceObj.transform.SetParent(card.transform, false);
            RectTransform priceRt = priceObj.GetComponent<RectTransform>();
            priceRt.anchorMin = new Vector2(0.67f, 0.58f);
            priceRt.anchorMax = new Vector2(0.97f, 0.90f);
            priceRt.offsetMin = Vector2.zero;
            priceRt.offsetMax = Vector2.zero;
            TextMeshProUGUI priceTmp = UIStyleHelper.CreateTmp(priceObj.transform, "Txt", $"{pack.crystalCost:N0} Crystal", 20, theme.premiumCurrency, TextAlignmentOptions.Center);
            priceTmp.textWrappingMode = TextWrappingModes.NoWrap;

            ResourceExchangePackData captured = pack;
            GameObject buyGo = new GameObject($"Buy_{pack.productId}", typeof(RectTransform), typeof(Image), typeof(Button));
            buyGo.transform.SetParent(card.transform, false);
            RectTransform buyRt = buyGo.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0.67f, 0.12f);
            buyRt.anchorMax = new Vector2(0.97f, 0.54f);
            buyRt.offsetMin = Vector2.zero;
            buyRt.offsetMax = Vector2.zero;
            Image buyImg = buyGo.GetComponent<Image>();
            Color buyColor = isGold ? new Color(0.64f, 0.44f, 0.12f, 1f) : new Color(0.16f, 0.46f, 0.72f, 1f);
            buyImg.color = buyColor;
            Button buyBtn = buyGo.GetComponent<Button>();
            buyBtn.targetGraphic = buyImg;
            UIStyleHelper.ApplyButtonStates(buyBtn, buyColor);
            buyBtn.onClick.AddListener(() => OnBuyExchangeClicked(captured));
            TextMeshProUGUI buyLbl = UIStyleHelper.CreateTmp(buyGo.transform, "Label", "EXCHANGE", 19, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            buyLbl.textWrappingMode = TextWrappingModes.NoWrap;
            dynamicActionButtons.Add(buyBtn);
        }

        // =====================================================================
        // TAB 3: STARTER PACK (ONE-TIME MOCK IAP)
        // =====================================================================

        private void RebuildStarterPackTab(DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets, CrystalShopManager shop)
        {
            if (starterTabContent == null) return;
            ClearChildren(starterTabContent);

            StarterPackDefinition pack = shop.GetStarterPackDefinition();
            if (pack == null) return;

            bool isOwned = shop.IsStarterPackPurchased;
            Color accent = isOwned ? new Color(0.36f, 0.80f, 0.50f, 0.95f) : new Color(1.00f, 0.64f, 0.20f, 0.98f);

            GameObject card = new GameObject("StarterPackFeaturedCard", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            card.transform.SetParent(starterTabContent, false);
            LayoutElement cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 520f;
            card.GetComponent<Image>().color = new Color(0.14f, 0.09f, 0.24f, 0.98f);

            VerticalLayoutGroup vlg = card.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(26, 26, 22, 24);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Top Banner Strip
            GameObject banner = new GameObject("Banner", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            banner.transform.SetParent(card.transform, false);
            banner.GetComponent<LayoutElement>().preferredHeight = 46f;
            banner.GetComponent<Image>().color = isOwned
                ? new Color(0.14f, 0.36f, 0.22f, 0.95f)
                : new Color(0.56f, 0.28f, 0.08f, 0.95f);
            TextMeshProUGUI bannerTxt = UIStyleHelper.CreateTmp(
                banner.transform,
                "Txt",
                isOwned ? "OWNED — ONE-TIME BUNDLE CLAIMED" : "ONE-TIME NEW PLAYER OFFER  •  MOCK IAP",
                19,
                Color.white);
            bannerTxt.textWrappingMode = TextWrappingModes.NoWrap;

            // Icon + Title Row
            GameObject headerRow = new GameObject("HeaderRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            headerRow.transform.SetParent(card.transform, false);
            headerRow.GetComponent<LayoutElement>().preferredHeight = 110f;
            HorizontalLayoutGroup hRow = headerRow.GetComponent<HorizontalLayoutGroup>();
            hRow.spacing = 16f;
            hRow.childAlignment = TextAnchor.MiddleLeft;
            hRow.childControlWidth = true;
            hRow.childControlHeight = true;
            hRow.childForceExpandWidth = false;

            GameObject iconBox = new GameObject("ChestIconBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconBox.transform.SetParent(headerRow.transform, false);
            LayoutElement iconLe = iconBox.GetComponent<LayoutElement>();
            iconLe.preferredWidth = 104f;
            iconLe.preferredHeight = 104f;
            iconBox.GetComponent<Image>().color = new Color(0.08f, 0.05f, 0.16f, 0.90f);

            GameObject chestImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            chestImgObj.transform.SetParent(iconBox.transform, false);
            UIStyleHelper.Stretch(chestImgObj, 10f, 10f, 10f, 10f);
            Image chestImg = chestImgObj.GetComponent<Image>();
            Sprite starterSprite = pack.icon != null ? pack.icon : (assets != null ? assets.decorTreasureChest : null);
            if (starterSprite != null)
            {
                chestImg.sprite = starterSprite;
                chestImg.preserveAspect = true;
                chestImg.color = Color.white;
            }
            else
            {
                chestImg.color = accent;
            }

            GameObject titleCol = new GameObject("TitleCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            titleCol.transform.SetParent(headerRow.transform, false);
            titleCol.GetComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalLayoutGroup tcVlg = titleCol.GetComponent<VerticalLayoutGroup>();
            tcVlg.spacing = 4f;
            tcVlg.childControlWidth = true;
            tcVlg.childControlHeight = true;
            tcVlg.childForceExpandWidth = true;

            GameObject pNameObj = new GameObject("PackName", typeof(RectTransform), typeof(LayoutElement));
            pNameObj.transform.SetParent(titleCol.transform, false);
            pNameObj.GetComponent<LayoutElement>().preferredHeight = 38f;
            UIStyleHelper.CreateTmp(pNameObj.transform, "Txt", pack.displayName.ToUpperInvariant(), 30, theme.primaryText, TextAlignmentOptions.Left);

            GameObject pDescObj = new GameObject("PackDesc", typeof(RectTransform), typeof(LayoutElement));
            pDescObj.transform.SetParent(titleCol.transform, false);
            pDescObj.GetComponent<LayoutElement>().preferredHeight = 58f;
            TextMeshProUGUI pDescTmp = UIStyleHelper.CreateTmp(pDescObj.transform, "Txt", pack.description, 16, theme.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            pDescTmp.textWrappingMode = TextWrappingModes.Normal;

            // Rewards Box
            GameObject rewardsBox = new GameObject("RewardsBox", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            rewardsBox.transform.SetParent(card.transform, false);
            rewardsBox.GetComponent<LayoutElement>().minHeight = 190f;
            rewardsBox.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.16f, 0.94f);
            VerticalLayoutGroup rVlg = rewardsBox.GetComponent<VerticalLayoutGroup>();
            rVlg.padding = new RectOffset(18, 18, 14, 14);
            rVlg.spacing = 10f;
            rVlg.childControlWidth = true;
            rVlg.childControlHeight = true;
            rVlg.childForceExpandWidth = true;
            rVlg.childForceExpandHeight = false;

            CreateRewardRow(rewardsBox.transform, assets != null ? assets.iconGemPurple : null, $"+{pack.crystalReward:N0} Crystals", theme.premiumCurrency);
            CreateRewardRow(rewardsBox.transform, assets != null ? assets.iconGemGold : null, $"+{pack.goldReward:N0} Gold", theme.primaryText);
            CreateRewardRow(rewardsBox.transform, assets != null ? assets.iconGemBlue : null, $"+{pack.soulReward:N0} Soul", new Color(0.56f, 0.88f, 1.00f, 1f));
            if (!string.IsNullOrWhiteSpace(pack.bonusSkinName))
            {
                CreateRewardRow(rewardsBox.transform, assets != null ? assets.iconCrown : null, $"Exclusive Skin: {pack.bonusSkinName} (Cosmetic)", new Color(1.00f, 0.68f, 0.36f, 1f));
            }

            // Price & Buy / OWNED Button
            GameObject priceRow = new GameObject("PriceRow", typeof(RectTransform), typeof(LayoutElement));
            priceRow.transform.SetParent(card.transform, false);
            priceRow.GetComponent<LayoutElement>().preferredHeight = 34f;
            string priceNote = isOwned
                ? $"Purchased on {FormatTimestamp(shop.StarterPackPurchasedAtUtc)}"
                : $"Mock IAP Price: <color=#FFD76A>{pack.displayPrice}</color>  •  <color=#AEB3C9>No Real Payment</color>";
            UIStyleHelper.CreateTmp(priceRow.transform, "Txt", priceNote, 19, theme.normalText, TextAlignmentOptions.Center, FontStyles.Bold);

            StarterPackDefinition captured = pack;
            Color btnColor = isOwned ? new Color(0.22f, 0.34f, 0.26f, 0.90f) : theme.primaryButton;
            Button buyBtn = CreateCleanSolidButton(
                card.transform,
                "StarterPackBuyBtn",
                isOwned ? "OWNED" : $"BUY STARTER PACK ({pack.displayPrice})",
                btnColor,
                78f,
                isOwned ? (UnityEngine.Events.UnityAction)null : (() => OnBuyStarterPackClicked(captured)));
            buyBtn.interactable = !isOwned && !isSubmitting;
            if (!isOwned)
            {
                dynamicActionButtons.Add(buyBtn);
            }
        }

        private static void CreateRewardRow(Transform parent, Sprite icon, string text, Color textColor)
        {
            GameObject row = new GameObject("RewardRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = 36f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconObj.transform.SetParent(row.transform, false);
            LayoutElement ile = iconObj.GetComponent<LayoutElement>();
            ile.preferredWidth = 32f;
            ile.preferredHeight = 32f;
            Image img = iconObj.GetComponent<Image>();
            if (icon != null)
            {
                img.sprite = icon;
                img.preserveAspect = true;
                img.color = Color.white;
            }
            else
            {
                img.color = textColor;
            }

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(LayoutElement));
            txtObj.transform.SetParent(row.transform, false);
            txtObj.GetComponent<LayoutElement>().flexibleWidth = 1f;
            TextMeshProUGUI tmp = UIStyleHelper.CreateTmp(txtObj.transform, "Txt", text, 21, textColor, TextAlignmentOptions.Left, FontStyles.Bold);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
        }

        // =====================================================================
        // TAB 4: MONSTER SKINS (COSMETIC ONLY)
        // =====================================================================

        private void RebuildMonsterSkinsTab(DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets, CrystalShopManager shop)
        {
            if (skinsTabContent == null) return;
            ClearChildren(skinsTabContent);

            IReadOnlyList<MonsterSkinDefinition> skins = shop.GetMonsterSkins();
            if (skins == null || skins.Count == 0) return;

            for (int i = 0; i < skins.Count; i++)
            {
                MonsterSkinDefinition skin = skins[i];
                if (skin == null) continue;
                CreateMonsterSkinCard(skinsTabContent, skin, i, theme, assets, shop);
            }
        }

        private void CreateMonsterSkinCard(
            Transform parent,
            MonsterSkinDefinition skin,
            int index,
            DreamDungeonUITheme theme,
            DreamDungeonUIAssetDatabase assets,
            CrystalShopManager shop)
        {
            bool owned = shop.IsSkinOwned(skin.skinId);
            bool equipped = shop.IsSkinEquipped(skin.skinId);
            Color rarityColor = skin.GetCategoryColor();

            GameObject card = new GameObject($"Skin_{skin.skinId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(parent, false);
            LayoutElement cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 166f;
            cardLe.preferredHeight = 166f;
            card.GetComponent<Image>().color = equipped
                ? new Color(0.14f, 0.16f, 0.24f, 0.98f)
                : new Color(0.10f, 0.08f, 0.19f, 0.96f);

            Color borderAccent = equipped ? new Color(0.40f, 0.92f, 0.56f, 0.95f) : rarityColor;
            CreateAccentLine(card.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), 2f, borderAccent);
            CreateAccentLine(card.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), 2f, new Color(0.24f, 0.18f, 0.42f, 0.80f));
            CreateLeftAccentStrip(card.transform, borderAccent);

            // 1. Skin Preview Icon + Tint
            GameObject iconBg = new GameObject("SkinPreviewBg", typeof(RectTransform), typeof(Image));
            iconBg.transform.SetParent(card.transform, false);
            RectTransform ibRt = iconBg.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0.03f, 0.12f);
            ibRt.anchorMax = new Vector2(0.19f, 0.88f);
            ibRt.offsetMin = Vector2.zero;
            ibRt.offsetMax = Vector2.zero;
            Color auraBg = skin.auraColor.a > 0.01f
                ? new Color(skin.auraColor.r * 0.25f, skin.auraColor.g * 0.25f, skin.auraColor.b * 0.25f, 0.92f)
                : new Color(0.06f, 0.04f, 0.13f, 0.88f);
            iconBg.GetComponent<Image>().color = auraBg;

            GameObject iconObj = new GameObject("SkinPreviewIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconBg.transform, false);
            UIStyleHelper.Stretch(iconObj, 10f, 10f, 10f, 10f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite previewSprite = skin.previewSprite != null
                ? skin.previewSprite
                : (assets != null ? assets.GetMonsterFallbackIcon(index) : null);
            if (previewSprite != null)
            {
                iconImg.sprite = previewSprite;
                iconImg.preserveAspect = true;
                iconImg.color = skin.visualTint;
            }
            else
            {
                iconImg.color = skin.visualTint;
            }

            // 2. Skin Name, Category Label, Description
            GameObject nameObj = new GameObject("SkinName", typeof(RectTransform));
            nameObj.transform.SetParent(card.transform, false);
            RectTransform nameRt = nameObj.GetComponent<RectTransform>();
            nameRt.anchorMin = new Vector2(0.21f, 0.64f);
            nameRt.anchorMax = new Vector2(0.67f, 0.93f);
            nameRt.offsetMin = Vector2.zero;
            nameRt.offsetMax = Vector2.zero;
            TextMeshProUGUI nameTmp = UIStyleHelper.CreateTmp(nameObj.transform, "Txt", skin.displayName, 21, theme.primaryText, TextAlignmentOptions.Left);
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject catObj = new GameObject("CategoryBadge", typeof(RectTransform));
            catObj.transform.SetParent(card.transform, false);
            RectTransform catRt = catObj.GetComponent<RectTransform>();
            catRt.anchorMin = new Vector2(0.21f, 0.42f);
            catRt.anchorMax = new Vector2(0.67f, 0.64f);
            catRt.offsetMin = Vector2.zero;
            catRt.offsetMax = Vector2.zero;
            string statusSuffix = equipped ? "  •  <color=#66F088>EQUIPPED</color>" : (owned ? "  •  <color=#AEB3C9>OWNED</color>" : string.Empty);
            TextMeshProUGUI catTmp = UIStyleHelper.CreateTmp(
                catObj.transform,
                "Txt",
                $"{skin.GetCategoryDisplayLabel()}{statusSuffix}",
                15,
                rarityColor,
                TextAlignmentOptions.Left,
                FontStyles.Bold);
            catTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject descObj = new GameObject("Description", typeof(RectTransform));
            descObj.transform.SetParent(card.transform, false);
            RectTransform descRt = descObj.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0.21f, 0.07f);
            descRt.anchorMax = new Vector2(0.67f, 0.42f);
            descRt.offsetMin = Vector2.zero;
            descRt.offsetMax = Vector2.zero;
            TextMeshProUGUI descTmp = UIStyleHelper.CreateTmp(descObj.transform, "Txt", skin.description, 14, theme.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            descTmp.textWrappingMode = TextWrappingModes.Normal;

            // 3. Price / Status + Action Button (Buy / Equip / Unequip / Starter Pack)
            GameObject priceObj = new GameObject("PriceOrStatus", typeof(RectTransform));
            priceObj.transform.SetParent(card.transform, false);
            RectTransform priceRt = priceObj.GetComponent<RectTransform>();
            priceRt.anchorMin = new Vector2(0.69f, 0.60f);
            priceRt.anchorMax = new Vector2(0.97f, 0.90f);
            priceRt.offsetMin = Vector2.zero;
            priceRt.offsetMax = Vector2.zero;

            string topLabel;
            Color topColor;
            if (equipped)
            {
                topLabel = "EQUIPPED";
                topColor = new Color(0.42f, 0.94f, 0.58f, 1f);
            }
            else if (owned)
            {
                topLabel = "OWNED";
                topColor = new Color(0.76f, 0.84f, 0.96f, 1f);
            }
            else if (skin.isStarterPackExclusive)
            {
                topLabel = "STARTER PACK";
                topColor = new Color(1.00f, 0.66f, 0.28f, 1f);
            }
            else
            {
                topLabel = $"{skin.crystalCost:N0} Crystal";
                topColor = theme.premiumCurrency;
            }
            TextMeshProUGUI priceTmp = UIStyleHelper.CreateTmp(priceObj.transform, "Txt", topLabel, 19, topColor, TextAlignmentOptions.Center);
            priceTmp.textWrappingMode = TextWrappingModes.NoWrap;

            MonsterSkinDefinition captured = skin;
            GameObject actionGo = new GameObject($"SkinAction_{skin.skinId}", typeof(RectTransform), typeof(Image), typeof(Button));
            actionGo.transform.SetParent(card.transform, false);
            RectTransform actRt = actionGo.GetComponent<RectTransform>();
            actRt.anchorMin = new Vector2(0.69f, 0.12f);
            actRt.anchorMax = new Vector2(0.97f, 0.54f);
            actRt.offsetMin = Vector2.zero;
            actRt.offsetMax = Vector2.zero;
            Image actImg = actionGo.GetComponent<Image>();
            Button actBtn = actionGo.GetComponent<Button>();
            actBtn.targetGraphic = actImg;

            string btnText;
            Color btnColor;
            if (equipped)
            {
                btnText = "UNEQUIP";
                btnColor = theme.secondaryButton;
                actBtn.onClick.AddListener(() => OnUnequipSkinClicked(captured));
            }
            else if (owned)
            {
                btnText = "EQUIP";
                btnColor = theme.success;
                actBtn.onClick.AddListener(() => OnEquipSkinClicked(captured));
            }
            else if (skin.isStarterPackExclusive)
            {
                btnText = "VIEW PACK";
                btnColor = new Color(0.62f, 0.34f, 0.12f, 1f);
                actBtn.onClick.AddListener(() => SelectTab(CrystalShopCategory.StarterPack, playSfx: true));
            }
            else
            {
                btnText = "BUY";
                btnColor = new Color(0.46f, 0.24f, 0.76f, 1f);
                actBtn.onClick.AddListener(() => OnBuySkinClicked(captured));
            }

            actImg.color = btnColor;
            UIStyleHelper.ApplyButtonStates(actBtn, btnColor);
            TextMeshProUGUI actLbl = UIStyleHelper.CreateTmp(actionGo.transform, "Label", btnText, 19, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            actLbl.textWrappingMode = TextWrappingModes.NoWrap;
            dynamicActionButtons.Add(actBtn);
        }

        // =====================================================================
        // TAB 5: RESOURCE BOOSTERS (4 BOOSTERS + LIVE HH:MM:SS COUNTDOWN)
        // =====================================================================

        private void RebuildResourceBoostersTab(DreamDungeonUITheme theme, DreamDungeonUIAssetDatabase assets, CrystalShopManager shop)
        {
            if (boostersTabContent == null) return;
            ClearChildren(boostersTabContent);
            boosterTimerBindings.Clear();

            // Active Boosters Live Status Summary Card
            GameObject activeCard = new GameObject("ActiveBoostersBanner", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            activeCard.transform.SetParent(boostersTabContent, false);
            LayoutElement acLe = activeCard.GetComponent<LayoutElement>();
            acLe.minHeight = 104f;
            acLe.preferredHeight = 104f;
            activeCard.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.20f, 0.96f);

            VerticalLayoutGroup acVlg = activeCard.GetComponent<VerticalLayoutGroup>();
            acVlg.padding = new RectOffset(18, 18, 10, 10);
            acVlg.spacing = 6f;
            acVlg.childControlWidth = true;
            acVlg.childControlHeight = true;
            acVlg.childForceExpandWidth = true;
            acVlg.childForceExpandHeight = false;

            GameObject acTitle = new GameObject("Title", typeof(RectTransform), typeof(LayoutElement));
            acTitle.transform.SetParent(activeCard.transform, false);
            acTitle.GetComponent<LayoutElement>().preferredHeight = 24f;
            UIStyleHelper.CreateTmp(acTitle.transform, "Txt", "ACTIVE BOOSTER TIMERS (LIVE)", 16, theme.primaryText, TextAlignmentOptions.Left);

            GameObject goldRow = new GameObject("GoldTimerRow", typeof(RectTransform), typeof(LayoutElement));
            goldRow.transform.SetParent(activeCard.transform, false);
            goldRow.GetComponent<LayoutElement>().preferredHeight = 26f;
            goldBoosterBannerText = UIStyleHelper.CreateTmp(goldRow.transform, "Txt", "2x Gold Booster: Inactive", 18, theme.normalText, TextAlignmentOptions.Left, FontStyles.Bold);

            GameObject soulRow = new GameObject("SoulTimerRow", typeof(RectTransform), typeof(LayoutElement));
            soulRow.transform.SetParent(activeCard.transform, false);
            soulRow.GetComponent<LayoutElement>().preferredHeight = 26f;
            soulBoosterBannerText = UIStyleHelper.CreateTmp(soulRow.transform, "Txt", "2x Soul Booster: Inactive", 18, theme.normalText, TextAlignmentOptions.Left, FontStyles.Bold);

            IReadOnlyList<ResourceBoosterDefinition> boosters = shop.GetResourceBoosters();
            if (boosters == null || boosters.Count == 0) return;

            for (int i = 0; i < boosters.Count; i++)
            {
                ResourceBoosterDefinition booster = boosters[i];
                if (booster == null) continue;
                CreateBoosterCard(boostersTabContent, booster, theme, assets, shop);
            }
        }

        private void CreateBoosterCard(
            Transform parent,
            ResourceBoosterDefinition booster,
            DreamDungeonUITheme theme,
            DreamDungeonUIAssetDatabase assets,
            CrystalShopManager shop)
        {
            bool isGold = booster.boosterType == ResourceBoosterType.Gold2x;
            bool isActive = shop.IsBoosterActive(booster.boosterType);
            Color accent = isGold ? new Color(0.98f, 0.78f, 0.24f, 0.95f) : new Color(0.38f, 0.82f, 1.00f, 0.95f);

            GameObject card = new GameObject($"Booster_{booster.productId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(parent, false);
            LayoutElement cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 154f;
            cardLe.preferredHeight = 154f;
            card.GetComponent<Image>().color = isGold
                ? new Color(0.14f, 0.11f, 0.18f, 0.96f)
                : new Color(0.08f, 0.11f, 0.22f, 0.96f);

            CreateAccentLine(card.transform, "TopBorder", new Vector2(0f, 1f), new Vector2(1f, 1f), 2f, accent);
            CreateAccentLine(card.transform, "BottomBorder", new Vector2(0f, 0f), new Vector2(1f, 0f), 2f, new Color(0.24f, 0.18f, 0.42f, 0.80f));
            CreateLeftAccentStrip(card.transform, accent);

            // Icon
            GameObject iconBg = new GameObject("IconBg", typeof(RectTransform), typeof(Image));
            iconBg.transform.SetParent(card.transform, false);
            RectTransform ibRt = iconBg.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0.03f, 0.14f);
            ibRt.anchorMax = new Vector2(0.18f, 0.86f);
            ibRt.offsetMin = Vector2.zero;
            ibRt.offsetMax = Vector2.zero;
            iconBg.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.13f, 0.85f);

            GameObject iconObj = new GameObject("BoosterIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(iconBg.transform, false);
            UIStyleHelper.Stretch(iconObj, 10f, 10f, 10f, 10f);
            Image iconImg = iconObj.GetComponent<Image>();
            Sprite spr = booster.icon != null ? booster.icon : (assets != null ? (isGold ? assets.iconGemGold : assets.iconGemBlue) : null);
            if (spr != null)
            {
                iconImg.sprite = spr;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = accent;
            }

            // Title, Description, Live Timer
            GameObject titleObj = new GameObject("BoosterName", typeof(RectTransform));
            titleObj.transform.SetParent(card.transform, false);
            RectTransform tRt = titleObj.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.20f, 0.62f);
            tRt.anchorMax = new Vector2(0.66f, 0.92f);
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;
            TextMeshProUGUI titleTmp = UIStyleHelper.CreateTmp(titleObj.transform, "Txt", booster.displayName, 22, isGold ? theme.primaryText : new Color(0.56f, 0.88f, 1.00f, 1f), TextAlignmentOptions.Left);
            titleTmp.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject descObj = new GameObject("BoosterDesc", typeof(RectTransform));
            descObj.transform.SetParent(card.transform, false);
            RectTransform dRt = descObj.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0.20f, 0.34f);
            dRt.anchorMax = new Vector2(0.66f, 0.62f);
            dRt.offsetMin = Vector2.zero;
            dRt.offsetMax = Vector2.zero;
            TextMeshProUGUI descTmp = UIStyleHelper.CreateTmp(descObj.transform, "Txt", booster.description, 14, theme.mutedText, TextAlignmentOptions.TopLeft, FontStyles.Normal);
            descTmp.textWrappingMode = TextWrappingModes.Normal;

            GameObject timerObj = new GameObject("LiveTimer", typeof(RectTransform));
            timerObj.transform.SetParent(card.transform, false);
            RectTransform tmRt = timerObj.GetComponent<RectTransform>();
            tmRt.anchorMin = new Vector2(0.20f, 0.08f);
            tmRt.anchorMax = new Vector2(0.66f, 0.32f);
            tmRt.offsetMin = Vector2.zero;
            tmRt.offsetMax = Vector2.zero;
            string initialTimer = isActive
                ? $"<color=#66F088>ACTIVE • {shop.FormatRemainingBoosterTime(booster.boosterType)}</color>"
                : "<color=#AEB3C9>Inactive</color>";
            TextMeshProUGUI timerTmp = UIStyleHelper.CreateTmp(timerObj.transform, "Txt", initialTimer, 15, theme.normalText, TextAlignmentOptions.Left, FontStyles.Bold);
            timerTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Price + Buy / Extend Button
            GameObject priceObj = new GameObject("Price", typeof(RectTransform));
            priceObj.transform.SetParent(card.transform, false);
            RectTransform priceRt = priceObj.GetComponent<RectTransform>();
            priceRt.anchorMin = new Vector2(0.68f, 0.58f);
            priceRt.anchorMax = new Vector2(0.97f, 0.90f);
            priceRt.offsetMin = Vector2.zero;
            priceRt.offsetMax = Vector2.zero;
            TextMeshProUGUI priceTmp = UIStyleHelper.CreateTmp(priceObj.transform, "Txt", $"{booster.crystalCost:N0} Crystal", 20, theme.premiumCurrency, TextAlignmentOptions.Center);
            priceTmp.textWrappingMode = TextWrappingModes.NoWrap;

            ResourceBoosterDefinition captured = booster;
            GameObject buyGo = new GameObject($"Buy_{booster.productId}", typeof(RectTransform), typeof(Image), typeof(Button));
            buyGo.transform.SetParent(card.transform, false);
            RectTransform buyRt = buyGo.GetComponent<RectTransform>();
            buyRt.anchorMin = new Vector2(0.68f, 0.12f);
            buyRt.anchorMax = new Vector2(0.97f, 0.54f);
            buyRt.offsetMin = Vector2.zero;
            buyRt.offsetMax = Vector2.zero;
            Image buyImg = buyGo.GetComponent<Image>();
            Color buyColor = isGold ? new Color(0.64f, 0.44f, 0.12f, 1f) : new Color(0.16f, 0.46f, 0.72f, 1f);
            buyImg.color = buyColor;
            Button buyBtn = buyGo.GetComponent<Button>();
            buyBtn.targetGraphic = buyImg;
            UIStyleHelper.ApplyButtonStates(buyBtn, buyColor);
            buyBtn.onClick.AddListener(() => OnBuyBoosterClicked(captured));
            TextMeshProUGUI buyLbl = UIStyleHelper.CreateTmp(buyGo.transform, "Label", isActive ? "EXTEND" : "BUY", 21, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            buyLbl.textWrappingMode = TextWrappingModes.NoWrap;
            dynamicActionButtons.Add(buyBtn);

            boosterTimerBindings.Add(new BoosterTimerBinding
            {
                BoosterType = booster.boosterType,
                TimerText = timerTmp,
                ActionButtonLabel = buyLbl,
                LastKnownActive = isActive
            });
        }

        // =====================================================================
        // SHARED UI HELPERS, HISTORY, FOOTER, POPUPS
        // =====================================================================

        private static void CreateLeftAccentStrip(Transform parent, Color accentColor)
        {
            GameObject leftBar = new GameObject("LeftAccent", typeof(RectTransform), typeof(Image));
            leftBar.transform.SetParent(parent, false);
            RectTransform lbRt = leftBar.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(0f, 1f);
            lbRt.pivot = new Vector2(0f, 0.5f);
            lbRt.sizeDelta = new Vector2(8f, 0f);
            Image img = leftBar.GetComponent<Image>();
            img.color = accentColor;
            img.raycastTarget = false;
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
            fLe.minHeight = 70f;
            fLe.preferredHeight = 70f;
            footer.GetComponent<Image>().color = new Color(0.07f, 0.05f, 0.14f, 0.98f);

            VerticalLayoutGroup fVlg = footer.GetComponent<VerticalLayoutGroup>();
            fVlg.padding = new RectOffset(14, 14, 8, 8);
            fVlg.spacing = 2f;
            fVlg.childControlWidth = true;
            fVlg.childControlHeight = true;
            fVlg.childForceExpandWidth = true;
            fVlg.childForceExpandHeight = false;

            GameObject line1 = new GameObject("FooterTitle", typeof(RectTransform), typeof(LayoutElement));
            line1.transform.SetParent(footer.transform, false);
            line1.GetComponent<LayoutElement>().preferredHeight = 26f;
            TextMeshProUGUI l1 = UIStyleHelper.CreateTmp(line1.transform, "Txt", "DEMO SHOP", 19, theme.primaryText);
            l1.textWrappingMode = TextWrappingModes.NoWrap;

            GameObject line2 = new GameObject("FooterSub", typeof(RectTransform), typeof(LayoutElement));
            line2.transform.SetParent(footer.transform, false);
            line2.GetComponent<LayoutElement>().preferredHeight = 22f;
            TextMeshProUGUI l2 = UIStyleHelper.CreateTmp(line2.transform, "Txt", "Fake Purchase - No Real Payment", 15, theme.mutedText, TextAlignmentOptions.Center, FontStyles.Normal);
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
            rt.anchorMin = new Vector2(0.08f, 0.26f);
            rt.anchorMax = new Vector2(0.92f, 0.74f);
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
            confirmTitleText = UIStyleHelper.CreateTmp(titleObj.transform, "Txt", "CONFIRM PURCHASE", 27, theme.primaryText);

            GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(LayoutElement));
            bodyObj.transform.SetParent(content.transform, false);
            bodyObj.GetComponent<LayoutElement>().preferredHeight = 220f;
            confirmBodyText = UIStyleHelper.CreateTmp(bodyObj.transform, "Txt", "", 20, theme.normalText, TextAlignmentOptions.Center, FontStyles.Normal);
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
            TextMeshProUGUI lbl = UIStyleHelper.CreateTmp(go.transform, "Label", label, 22, Color.white);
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
            rt.anchorMin = new Vector2(0.09f, 0.27f);
            rt.anchorMax = new Vector2(0.91f, 0.73f);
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
            imgObj.GetComponent<LayoutElement>().preferredHeight = 155f;
            resultPopupGraphic = imgObj.GetComponent<Image>();
            if (assets != null && assets.popupPurchaseSuccess != null)
            {
                resultPopupGraphic.sprite = assets.popupPurchaseSuccess;
                resultPopupGraphic.preserveAspect = true;
            }

            GameObject msgObj = new GameObject("Message", typeof(RectTransform), typeof(LayoutElement));
            msgObj.transform.SetParent(content.transform, false);
            msgObj.GetComponent<LayoutElement>().preferredHeight = 125f;
            resultPopupMessageText = UIStyleHelper.CreateTmp(msgObj.transform, "Txt", "", 19, theme.normalText);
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
