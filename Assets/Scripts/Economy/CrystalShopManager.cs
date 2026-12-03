using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace DreamDungeon
{
    /// <summary>
    /// Manages DREAM DUNGEON's Complete Mock IAP Expansion systems:
    /// - System A: Resource Exchange (Crystal -> Gold / Soul)
    /// - System B: Starter Pack (One-time Mock IAP — no real payment)
    /// - System C: Exclusive Monster Skins (Cosmetic ONLY — zero stat modifications)
    /// - System D: Resource Boosters (Temporary 2x Gold / 2x Soul on Raid rewards)
    ///
    /// Reuses existing CrystalManager, CurrencyManager, SaveManager, PlayerDatabaseManager,
    /// BossDatabase, and MonsterDatabase without creating duplicate managers.
    ///
    /// Note on Booster Timestamps:
    /// Booster expiries are persisted as UTC Unix timestamps (seconds) using client-side
    /// DateTimeOffset.UtcNow. Local UTC clocks can be altered offline on a device; a production
    /// live-ops backend would validate timestamps against server time.
    /// </summary>
    public sealed class CrystalShopManager : MonoBehaviour
    {
        public static CrystalShopManager Instance { get; private set; }

        public const string LocalSaveKey = SaveManager.PermanentCrystalShopSaveKey;
        public const string StarterPackProductId = "starter_pack_new_player";
        public const string StarterBonusSkinId = "skin_cave_dragon_ember";
        public const float ActiveBoosterMultiplier = 2.0f;

        private bool starterPackPurchased;
        private string starterPackPurchasedAtUtc = string.Empty;
        private readonly HashSet<string> ownedSkinIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> equippedSkinsByUnit = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private long goldBoosterExpiresAtUtcUnix;
        private long soulBoosterExpiresAtUtcUnix;

        private readonly List<ResourceExchangePackData> exchangePacks = new List<ResourceExchangePackData>();
        private readonly List<MonsterSkinDefinition> monsterSkins = new List<MonsterSkinDefinition>();
        private readonly List<ResourceBoosterDefinition> resourceBoosters = new List<ResourceBoosterDefinition>();
        private StarterPackDefinition starterPackDefinition;

        private BossDatabase bossDatabase;
        private MonsterDatabase monsterDatabase;
        private bool catalogBuilt;
        private bool isProcessingPurchase;

        /// <summary>
        /// Injectable UTC Unix timestamp provider (seconds) for deterministic testing of booster expiry and stacking.
        /// Defaults to DateTimeOffset.UtcNow.ToUnixTimeSeconds().
        /// </summary>
        public Func<long> UtcNowUnixProvider { get; set; } = () => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        public bool IsProcessingPurchase => isProcessingPurchase;
        public bool IsStarterPackPurchased => starterPackPurchased;
        public string StarterPackPurchasedAtUtc => starterPackPurchasedAtUtc;
        public bool IsGoldBoosterActive => GetRemainingBoosterSeconds(ResourceBoosterType.Gold2x) > 0d;
        public bool IsSoulBoosterActive => GetRemainingBoosterSeconds(ResourceBoosterType.Soul2x) > 0d;

        public event Action OnStateChanged;
        public event Action<string, string> OnEquippedSkinChanged;
        public event Action<CrystalShopPurchaseResult> OnPurchaseCompleted;

        public static CrystalShopManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            CrystalShopManager existing = FindAnyObjectByType<CrystalShopManager>();
            if (existing != null)
            {
                Instance = existing;
                return Instance;
            }
            var go = new GameObject("CrystalShopManager");
            return go.AddComponent<CrystalShopManager>();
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

            LoadStateFromLocal();
            BuildCatalogIfNeeded();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ConfigureDatabases(BossDatabase bosses, MonsterDatabase monsters)
        {
            if (bosses != null) bossDatabase = bosses;
            if (monsters != null) monsterDatabase = monsters;
            catalogBuilt = false;
            BuildCatalogIfNeeded();
        }

        // =====================================================================
        // CATALOG ACCESSORS
        // =====================================================================

        public IReadOnlyList<ResourceExchangePackData> GetResourceExchangePacks()
        {
            BuildCatalogIfNeeded();
            return exchangePacks;
        }

        public ResourceExchangePackData FindExchangePack(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId)) return null;
            BuildCatalogIfNeeded();
            string clean = productId.Trim();
            for (int i = 0; i < exchangePacks.Count; i++)
            {
                if (string.Equals(exchangePacks[i].productId, clean, StringComparison.OrdinalIgnoreCase))
                    return exchangePacks[i];
            }
            return null;
        }

        public StarterPackDefinition GetStarterPackDefinition()
        {
            BuildCatalogIfNeeded();
            return starterPackDefinition;
        }

        public IReadOnlyList<MonsterSkinDefinition> GetMonsterSkins()
        {
            BuildCatalogIfNeeded();
            return monsterSkins;
        }

        public MonsterSkinDefinition FindSkin(string skinId)
        {
            if (string.IsNullOrWhiteSpace(skinId)) return null;
            BuildCatalogIfNeeded();
            string clean = skinId.Trim();
            for (int i = 0; i < monsterSkins.Count; i++)
            {
                if (string.Equals(monsterSkins[i].skinId, clean, StringComparison.OrdinalIgnoreCase))
                    return monsterSkins[i];
            }
            return null;
        }

        public IReadOnlyList<ResourceBoosterDefinition> GetResourceBoosters()
        {
            BuildCatalogIfNeeded();
            return resourceBoosters;
        }

        public ResourceBoosterDefinition FindBooster(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId)) return null;
            BuildCatalogIfNeeded();
            string clean = productId.Trim();
            for (int i = 0; i < resourceBoosters.Count; i++)
            {
                if (string.Equals(resourceBoosters[i].productId, clean, StringComparison.OrdinalIgnoreCase))
                    return resourceBoosters[i];
            }
            return null;
        }

        // =====================================================================
        // SYSTEM A — RESOURCE EXCHANGE (GOLD & SOUL)
        // =====================================================================

        public bool ValidateResourceExchange(string productId, out ResourceExchangePackData pack, out string error)
        {
            pack = FindExchangePack(productId);
            if (pack == null)
            {
                error = "Selected Resource Exchange pack does not exist.";
                return false;
            }
            if (pack.crystalCost <= 0 || pack.rewardAmount <= 0)
            {
                error = "Exchange pack has invalid cost or reward configuration.";
                return false;
            }
            if (isProcessingPurchase)
            {
                error = "Another purchase is already being processed. Please wait.";
                return false;
            }

            int balance = GetCurrentCrystalBalance();
            if (balance < pack.crystalCost)
            {
                error = $"Not enough Crystals. Need {pack.crystalCost:N0}, you have {balance:N0}.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public async Task<CrystalShopPurchaseResult> TryPurchaseResourceExchangeAsync(string productId)
        {
            if (!ValidateResourceExchange(productId, out ResourceExchangePackData pack, out string validationError))
            {
                return EmitPurchaseResult(false, productId, validationError);
            }

            isProcessingPurchase = true;
            bool deducted = false;
            try
            {
                deducted = await TryDeductCrystalsAsync(pack.crystalCost, $"exchange_{pack.productId}");
                if (!deducted)
                {
                    return EmitPurchaseResult(false, pack.productId, "Not enough Crystals or Crystal deduction failed.");
                }

                int goldGrant = pack.resourceType == ResourceExchangeType.Gold ? pack.rewardAmount : 0;
                int soulGrant = pack.resourceType == ResourceExchangeType.Soul ? pack.rewardAmount : 0;

                if (!TryGrantGoldAndSoul(goldGrant, soulGrant, out string grantError))
                {
                    RefundCrystalsOnFailure(pack.crystalCost);
                    return EmitPurchaseResult(false, pack.productId,
                        string.IsNullOrWhiteSpace(grantError) ? "Failed to grant resources. Crystals refunded." : $"{grantError} Crystals refunded.");
                }

                PersistStateAfterMutation();
                OnStateChanged?.Invoke();

                string currencyName = pack.resourceType == ResourceExchangeType.Gold ? "Gold" : "Soul";
                return EmitPurchaseResult(true, pack.productId,
                    $"Exchanged {pack.crystalCost:N0} Crystals for +{pack.rewardAmount:N0} {currencyName}!");
            }
            catch (Exception ex)
            {
                if (deducted)
                {
                    RefundCrystalsOnFailure(pack.crystalCost);
                }
                Debug.LogError($"[CrystalShopManager] Resource Exchange error: {ex.Message}");
                return EmitPurchaseResult(false, pack.productId, "Exchange failed unexpectedly. Crystals were refunded.");
            }
            finally
            {
                isProcessingPurchase = false;
            }
        }

        // =====================================================================
        // SYSTEM B — STARTER PACK (ONE-TIME MOCK IAP, NO REAL PAYMENT)
        // =====================================================================

        public bool ValidateStarterPackPurchase(bool confirmedByUser, out StarterPackDefinition pack, out string error)
        {
            pack = GetStarterPackDefinition();
            if (!confirmedByUser)
            {
                error = "Purchase must be confirmed before Starter Pack rewards can be granted.";
                return false;
            }
            if (pack == null)
            {
                error = "Starter Pack definition is unavailable.";
                return false;
            }
            if (isProcessingPurchase)
            {
                error = "Another purchase is already being processed. Please wait.";
                return false;
            }
            if (starterPackPurchased)
            {
                error = "Starter Pack has already been purchased on this account.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Executes the one-time Mock IAP Starter Pack purchase (NO real Google Play Billing, does NOT deduct Crystal).
        /// Grants 300 Crystal, 5,000 Gold, 200 Soul, and the exclusive Starter Cosmetic Skin.
        /// </summary>
        public async Task<CrystalShopPurchaseResult> TryPurchaseStarterPackAsync(bool confirmedByUser = true)
        {
            if (!ValidateStarterPackPurchase(confirmedByUser, out StarterPackDefinition pack, out string validationError))
            {
                return EmitPurchaseResult(false, StarterPackProductId, validationError);
            }

            isProcessingPurchase = true;
            try
            {
                await Task.Yield();

                // 1. Grant Gold & Soul first (fail-safe before marking purchased or crediting Crystal)
                if (!TryGrantGoldAndSoul(pack.goldReward, pack.soulReward, out string currencyError))
                {
                    return EmitPurchaseResult(false, pack.productId,
                        string.IsNullOrWhiteSpace(currencyError) ? "Failed to grant Starter Pack resources." : currencyError);
                }

                // 2. Credit 300 Crystals via existing CrystalManager (Mock IAP — no real payment)
                CrystalManager crystalMgr = CrystalManager.Instance ?? FindAnyObjectByType<CrystalManager>();
                if (crystalMgr == null)
                {
                    crystalMgr = gameObject.AddComponent<CrystalManager>();
                }
                if (crystalMgr.CrystalBalance < 0)
                {
                    crystalMgr.SyncFromPlayerDatabase(0, crystalMgr.TotalCrystalPurchased, crystalMgr.TotalCrystalSpent);
                }
                crystalMgr.CreditVerifiedPurchaseCrystals(pack.crystalReward);

                // 3. Record Mock IAP entry in PlayerDatabaseManager purchaseHistory if available
                if (PlayerDatabaseManager.Instance?.CurrentData != null)
                {
                    var data = PlayerDatabaseManager.Instance.CurrentData;
                    if (data.purchaseHistory == null) data.purchaseHistory = new List<CrystalPurchaseRecord>();
                    data.purchaseHistory.Add(new CrystalPurchaseRecord
                    {
                        productId = pack.productId,
                        transactionId = $"DEMO.STARTER.{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
                        store = "DemoShop",
                        purchaseDateUtc = DateTime.UtcNow.ToString("o"),
                        crystalAmount = pack.crystalReward,
                        purchaseStatus = PurchaseVerificationStatus.Fulfilled,
                        receiptHash = "DEMO_STARTER_PACK_NO_REAL_PAYMENT"
                    });
                }

                // 4. Grant exclusive Starter Cosmetic Skin (cosmetic only)
                string grantedSkinNote = string.Empty;
                if (!string.IsNullOrWhiteSpace(pack.bonusSkinId))
                {
                    ownedSkinIds.Add(pack.bonusSkinId.Trim());
                    MonsterSkinDefinition bonusSkin = FindSkin(pack.bonusSkinId);
                    if (bonusSkin != null)
                    {
                        if (!equippedSkinsByUnit.ContainsKey(bonusSkin.targetUnitId))
                        {
                            equippedSkinsByUnit[bonusSkin.targetUnitId] = bonusSkin.skinId;
                            OnEquippedSkinChanged?.Invoke(bonusSkin.targetUnitId, bonusSkin.skinId);
                        }
                        grantedSkinNote = $" + {bonusSkin.displayName}";
                    }
                }

                // 5. Mark permanently purchased
                starterPackPurchased = true;
                starterPackPurchasedAtUtc = DateTime.UtcNow.ToString("o");

                PersistStateAfterMutation();
                OnStateChanged?.Invoke();

                return EmitPurchaseResult(true, pack.productId,
                    $"Starter Pack unlocked! Received +{pack.crystalReward:N0} Crystals, +{pack.goldReward:N0} Gold, +{pack.soulReward:N0} Soul{grantedSkinNote}!\n(Mock IAP — No Real Payment)");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CrystalShopManager] Starter Pack purchase error: {ex.Message}");
                return EmitPurchaseResult(false, StarterPackProductId, "Starter Pack purchase failed unexpectedly.");
            }
            finally
            {
                isProcessingPurchase = false;
            }
        }

        // =====================================================================
        // SYSTEM C — EXCLUSIVE MONSTER SKINS (COSMETIC ONLY — ZERO STAT CHANGES)
        // =====================================================================

        public bool IsSkinOwned(string skinId)
        {
            return !string.IsNullOrWhiteSpace(skinId) && ownedSkinIds.Contains(skinId.Trim());
        }

        public string GetEquippedSkinId(string unitId)
        {
            if (string.IsNullOrWhiteSpace(unitId)) return string.Empty;
            return equippedSkinsByUnit.TryGetValue(unitId.Trim(), out string skinId) ? skinId : string.Empty;
        }

        public MonsterSkinDefinition GetEquippedSkin(string unitId)
        {
            string skinId = GetEquippedSkinId(unitId);
            if (string.IsNullOrEmpty(skinId)) return null;
            if (!IsSkinOwned(skinId)) return null;
            return FindSkin(skinId);
        }

        public bool IsSkinEquipped(string skinId)
        {
            MonsterSkinDefinition skin = FindSkin(skinId);
            if (skin == null || string.IsNullOrWhiteSpace(skin.targetUnitId)) return false;
            string equipped = GetEquippedSkinId(skin.targetUnitId);
            return string.Equals(equipped, skin.skinId, StringComparison.OrdinalIgnoreCase);
        }

        public bool ValidateSkinPurchase(string skinId, out MonsterSkinDefinition skin, out string error)
        {
            skin = FindSkin(skinId);
            if (skin == null)
            {
                error = "Selected Monster Skin does not exist.";
                return false;
            }
            if (isProcessingPurchase)
            {
                error = "Another purchase is already being processed. Please wait.";
                return false;
            }
            if (IsSkinOwned(skin.skinId))
            {
                error = $"{skin.displayName} is already owned.";
                return false;
            }
            if (skin.isStarterPackExclusive)
            {
                error = $"{skin.displayName} is exclusively included in the Starter Pack.";
                return false;
            }
            if (skin.crystalCost <= 0)
            {
                error = "Skin has an invalid Crystal price.";
                return false;
            }

            int balance = GetCurrentCrystalBalance();
            if (balance < skin.crystalCost)
            {
                error = $"Not enough Crystals. Need {skin.crystalCost:N0}, you have {balance:N0}.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public async Task<CrystalShopPurchaseResult> TryPurchaseSkinAsync(string skinId)
        {
            if (!ValidateSkinPurchase(skinId, out MonsterSkinDefinition skin, out string validationError))
            {
                return EmitPurchaseResult(false, skinId, validationError);
            }

            isProcessingPurchase = true;
            bool deducted = false;
            try
            {
                deducted = await TryDeductCrystalsAsync(skin.crystalCost, $"skin_{skin.skinId}");
                if (!deducted)
                {
                    return EmitPurchaseResult(false, skin.skinId, "Not enough Crystals or Crystal deduction failed.");
                }

                ownedSkinIds.Add(skin.skinId);

                // Auto-equip if no skin is currently equipped for this unit
                if (!equippedSkinsByUnit.ContainsKey(skin.targetUnitId))
                {
                    equippedSkinsByUnit[skin.targetUnitId] = skin.skinId;
                    OnEquippedSkinChanged?.Invoke(skin.targetUnitId, skin.skinId);
                }

                PersistStateAfterMutation();
                OnStateChanged?.Invoke();

                return EmitPurchaseResult(true, skin.skinId,
                    $"Unlocked cosmetic skin: {skin.displayName}!");
            }
            catch (Exception ex)
            {
                if (deducted)
                {
                    RefundCrystalsOnFailure(skin.crystalCost);
                }
                Debug.LogError($"[CrystalShopManager] Skin purchase error: {ex.Message}");
                return EmitPurchaseResult(false, skin.skinId, "Skin purchase failed unexpectedly. Crystals were refunded.");
            }
            finally
            {
                isProcessingPurchase = false;
            }
        }

        public bool TryEquipSkin(string skinId, out string error)
        {
            MonsterSkinDefinition skin = FindSkin(skinId);
            if (skin == null)
            {
                error = "Skin not found.";
                return false;
            }
            if (!IsSkinOwned(skin.skinId))
            {
                error = $"You do not own {skin.displayName} yet.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(skin.targetUnitId))
            {
                error = "Skin has no valid target unit.";
                return false;
            }

            equippedSkinsByUnit[skin.targetUnitId.Trim()] = skin.skinId;
            PersistStateAfterMutation();
            OnEquippedSkinChanged?.Invoke(skin.targetUnitId.Trim(), skin.skinId);
            OnStateChanged?.Invoke();

            error = string.Empty;
            return true;
        }

        public bool TryUnequipSkin(string unitId, out string error)
        {
            if (string.IsNullOrWhiteSpace(unitId))
            {
                error = "Invalid unit ID.";
                return false;
            }

            string cleanUnit = unitId.Trim();
            if (!equippedSkinsByUnit.Remove(cleanUnit))
            {
                error = "No skin is currently equipped for this unit.";
                return false;
            }

            PersistStateAfterMutation();
            OnEquippedSkinChanged?.Invoke(cleanUnit, string.Empty);
            OnStateChanged?.Invoke();

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Applies the equipped cosmetic skin tint to a 2D SpriteRenderer.
        /// Cosmetic ONLY — never modifies HP, ATK, DEF, Speed, or any gameplay stat.
        /// </summary>
        public static bool TryApplyEquippedSkinVisual(string unitId, SpriteRenderer spriteRenderer, out Color appliedColor)
        {
            appliedColor = Color.white;
            if (string.IsNullOrWhiteSpace(unitId) || spriteRenderer == null) return false;

            CrystalShopManager mgr = Instance ?? FindAnyObjectByType<CrystalShopManager>();
            if (mgr == null) return false;

            MonsterSkinDefinition skin = mgr.GetEquippedSkin(unitId);
            if (skin == null) return false;

            appliedColor = skin.visualTint;
            spriteRenderer.color = appliedColor;
            return true;
        }

        /// <summary>
        /// Applies the equipped cosmetic skin tint to a 3D fallback Renderer.
        /// Cosmetic ONLY — never modifies HP, ATK, DEF, Speed, or any gameplay stat.
        /// </summary>
        public static bool TryApplyEquippedSkinVisual(string unitId, Renderer renderer)
        {
            if (string.IsNullOrWhiteSpace(unitId) || renderer == null) return false;

            CrystalShopManager mgr = Instance ?? FindAnyObjectByType<CrystalShopManager>();
            if (mgr == null) return false;

            MonsterSkinDefinition skin = mgr.GetEquippedSkin(unitId);
            if (skin == null) return false;

            if (renderer.material != null)
            {
                renderer.material.color = skin.visualTint;
            }
            return true;
        }

        // =====================================================================
        // SYSTEM D — RESOURCE BOOSTER (2X GOLD / 2X SOUL FOR RAID REWARDS)
        // =====================================================================

        public long GetNowUtcUnix()
        {
            return UtcNowUnixProvider != null
                ? UtcNowUnixProvider()
                : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        public long GetBoosterExpiryUtcUnix(ResourceBoosterType type)
        {
            return type == ResourceBoosterType.Gold2x ? goldBoosterExpiresAtUtcUnix : soulBoosterExpiresAtUtcUnix;
        }

        public double GetRemainingBoosterSeconds(ResourceBoosterType type)
        {
            long expiry = GetBoosterExpiryUtcUnix(type);
            long now = GetNowUtcUnix();
            long remaining = expiry - now;
            return remaining > 0 ? (double)remaining : 0d;
        }

        public bool IsBoosterActive(ResourceBoosterType type)
        {
            return GetRemainingBoosterSeconds(type) > 0d;
        }

        /// <summary>
        /// Returns 2.0f when the Gold Booster is active, otherwise 1.0f.
        /// Same-type boosters NEVER multiply above 2.0f; expired boosters automatically return 1.0f.
        /// </summary>
        public float GetActiveGoldBoosterMultiplier()
        {
            return IsBoosterActive(ResourceBoosterType.Gold2x) ? ActiveBoosterMultiplier : 1.0f;
        }

        /// <summary>
        /// Returns 2.0f when the Soul Booster is active, otherwise 1.0f.
        /// Same-type boosters NEVER multiply above 2.0f; expired boosters automatically return 1.0f.
        /// </summary>
        public float GetActiveSoulBoosterMultiplier()
        {
            return IsBoosterActive(ResourceBoosterType.Soul2x) ? ActiveBoosterMultiplier : 1.0f;
        }

        public float GetActiveBoosterMultiplier(ResourceBoosterType type)
        {
            return IsBoosterActive(type) ? ActiveBoosterMultiplier : 1.0f;
        }

        public string FormatRemainingBoosterTime(ResourceBoosterType type)
        {
            long totalSeconds = (long)Math.Ceiling(GetRemainingBoosterSeconds(type));
            if (totalSeconds <= 0) return "00:00:00";

            long hours = totalSeconds / 3600;
            long minutes = (totalSeconds % 3600) / 60;
            long seconds = totalSeconds % 60;
            return $"{hours:00}:{minutes:00}:{seconds:00}";
        }

        public bool ValidateBoosterPurchase(string productId, out ResourceBoosterDefinition booster, out string error)
        {
            booster = FindBooster(productId);
            if (booster == null)
            {
                error = "Selected Resource Booster does not exist.";
                return false;
            }
            if (booster.crystalCost <= 0 || booster.durationSeconds <= 0)
            {
                error = "Booster has invalid cost or duration.";
                return false;
            }
            if (isProcessingPurchase)
            {
                error = "Another purchase is already being processed. Please wait.";
                return false;
            }

            int balance = GetCurrentCrystalBalance();
            if (balance < booster.crystalCost)
            {
                error = $"Not enough Crystals. Need {booster.crystalCost:N0}, you have {balance:N0}.";
                return false;
            }

            error = string.Empty;
            return true;
        }

        public async Task<CrystalShopPurchaseResult> TryPurchaseBoosterAsync(string productId)
        {
            if (!ValidateBoosterPurchase(productId, out ResourceBoosterDefinition booster, out string validationError))
            {
                return EmitPurchaseResult(false, productId, validationError);
            }

            isProcessingPurchase = true;
            bool deducted = false;
            try
            {
                deducted = await TryDeductCrystalsAsync(booster.crystalCost, $"booster_{booster.productId}");
                if (!deducted)
                {
                    return EmitPurchaseResult(false, booster.productId, "Not enough Crystals or Crystal deduction failed.");
                }

                // Stacking rule: extend remaining duration from max(now, currentExpiry) + durationSeconds;
                // multiplier stays capped at 2.0x (never stacks multiplicatively).
                long now = GetNowUtcUnix();
                bool wasActive;
                if (booster.boosterType == ResourceBoosterType.Gold2x)
                {
                    wasActive = goldBoosterExpiresAtUtcUnix > now;
                    long baseTime = Math.Max(now, goldBoosterExpiresAtUtcUnix);
                    goldBoosterExpiresAtUtcUnix = baseTime + booster.durationSeconds;
                }
                else
                {
                    wasActive = soulBoosterExpiresAtUtcUnix > now;
                    long baseTime = Math.Max(now, soulBoosterExpiresAtUtcUnix);
                    soulBoosterExpiresAtUtcUnix = baseTime + booster.durationSeconds;
                }

                PersistStateAfterMutation();
                OnStateChanged?.Invoke();

                string verb = wasActive ? "Extended" : "Activated";
                string remainingText = FormatRemainingBoosterTime(booster.boosterType);
                return EmitPurchaseResult(true, booster.productId,
                    $"{verb} {booster.displayName} (2x Raid Rewards)! Time remaining: {remainingText}.");
            }
            catch (Exception ex)
            {
                if (deducted)
                {
                    RefundCrystalsOnFailure(booster.crystalCost);
                }
                Debug.LogError($"[CrystalShopManager] Booster purchase error: {ex.Message}");
                return EmitPurchaseResult(false, booster.productId, "Booster purchase failed unexpectedly. Crystals were refunded.");
            }
            finally
            {
                isProcessingPurchase = false;
            }
        }

        // =====================================================================
        // SAVE / LOAD / CLOUD MERGE
        // =====================================================================

        public CrystalShopSaveState ExportSaveState()
        {
            var state = new CrystalShopSaveState
            {
                saveVersion = 2,
                starterPackPurchased = starterPackPurchased,
                starterPackPurchasedAtUtc = starterPackPurchasedAtUtc ?? string.Empty,
                goldBoosterExpiresAtUtcUnix = goldBoosterExpiresAtUtcUnix,
                soulBoosterExpiresAtUtcUnix = soulBoosterExpiresAtUtcUnix
            };

            foreach (string skinId in ownedSkinIds)
            {
                if (!string.IsNullOrWhiteSpace(skinId))
                    state.ownedSkinIds.Add(skinId);
            }

            foreach (var kvp in equippedSkinsByUnit)
            {
                if (!string.IsNullOrWhiteSpace(kvp.Key) && !string.IsNullOrWhiteSpace(kvp.Value))
                {
                    state.equippedSkins.Add(new EquippedSkinEntry
                    {
                        unitId = kvp.Key,
                        skinId = kvp.Value
                    });
                }
            }

            return state;
        }

        public void ImportSaveState(CrystalShopSaveState state, bool replace = false)
        {
            if (state == null) return;

            CrystalShopSaveState effective = replace ? state : MergeSaveStates(ExportSaveState(), state);

            starterPackPurchased = effective.starterPackPurchased;
            starterPackPurchasedAtUtc = effective.starterPackPurchasedAtUtc ?? string.Empty;
            goldBoosterExpiresAtUtcUnix = Math.Max(0L, effective.goldBoosterExpiresAtUtcUnix);
            soulBoosterExpiresAtUtcUnix = Math.Max(0L, effective.soulBoosterExpiresAtUtcUnix);

            ownedSkinIds.Clear();
            if (effective.ownedSkinIds != null)
            {
                for (int i = 0; i < effective.ownedSkinIds.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(effective.ownedSkinIds[i]))
                        ownedSkinIds.Add(effective.ownedSkinIds[i].Trim());
                }
            }

            equippedSkinsByUnit.Clear();
            if (effective.equippedSkins != null)
            {
                for (int i = 0; i < effective.equippedSkins.Count; i++)
                {
                    EquippedSkinEntry entry = effective.equippedSkins[i];
                    if (entry != null &&
                        !string.IsNullOrWhiteSpace(entry.unitId) &&
                        !string.IsNullOrWhiteSpace(entry.skinId) &&
                        ownedSkinIds.Contains(entry.skinId.Trim()))
                    {
                        equippedSkinsByUnit[entry.unitId.Trim()] = entry.skinId.Trim();
                    }
                }
            }

            OnStateChanged?.Invoke();
        }

        /// <summary>
        /// Safely merges two CrystalShopSaveState snapshots so Cloud Save & Account Linking
        /// never lose owned skins, duplicate the Starter Pack, or shorten active boosters.
        /// </summary>
        public static CrystalShopSaveState MergeSaveStates(CrystalShopSaveState primary, CrystalShopSaveState incoming)
        {
            if (primary == null && incoming == null) return new CrystalShopSaveState();
            if (primary == null) return incoming;
            if (incoming == null) return primary;

            var merged = new CrystalShopSaveState
            {
                saveVersion = Math.Max(primary.saveVersion, incoming.saveVersion),
                starterPackPurchased = primary.starterPackPurchased || incoming.starterPackPurchased,
                starterPackPurchasedAtUtc = !string.IsNullOrWhiteSpace(primary.starterPackPurchasedAtUtc)
                    ? primary.starterPackPurchasedAtUtc
                    : (incoming.starterPackPurchasedAtUtc ?? string.Empty),
                goldBoosterExpiresAtUtcUnix = Math.Max(primary.goldBoosterExpiresAtUtcUnix, incoming.goldBoosterExpiresAtUtcUnix),
                soulBoosterExpiresAtUtcUnix = Math.Max(primary.soulBoosterExpiresAtUtcUnix, incoming.soulBoosterExpiresAtUtcUnix)
            };

            var skinSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (primary.ownedSkinIds != null)
            {
                for (int i = 0; i < primary.ownedSkinIds.Count; i++)
                    if (!string.IsNullOrWhiteSpace(primary.ownedSkinIds[i]))
                        skinSet.Add(primary.ownedSkinIds[i].Trim());
            }
            if (incoming.ownedSkinIds != null)
            {
                for (int i = 0; i < incoming.ownedSkinIds.Count; i++)
                    if (!string.IsNullOrWhiteSpace(incoming.ownedSkinIds[i]))
                        skinSet.Add(incoming.ownedSkinIds[i].Trim());
            }
            merged.ownedSkinIds.AddRange(skinSet);

            var equippedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (primary.equippedSkins != null)
            {
                for (int i = 0; i < primary.equippedSkins.Count; i++)
                {
                    var e = primary.equippedSkins[i];
                    if (e != null && !string.IsNullOrWhiteSpace(e.unitId) && !string.IsNullOrWhiteSpace(e.skinId))
                        equippedMap[e.unitId.Trim()] = e.skinId.Trim();
                }
            }
            if (incoming.equippedSkins != null)
            {
                for (int i = 0; i < incoming.equippedSkins.Count; i++)
                {
                    var e = incoming.equippedSkins[i];
                    if (e != null && !string.IsNullOrWhiteSpace(e.unitId) && !string.IsNullOrWhiteSpace(e.skinId) &&
                        !equippedMap.ContainsKey(e.unitId.Trim()))
                    {
                        equippedMap[e.unitId.Trim()] = e.skinId.Trim();
                    }
                }
            }
            foreach (var kvp in equippedMap)
            {
                if (skinSet.Contains(kvp.Value))
                {
                    merged.equippedSkins.Add(new EquippedSkinEntry { unitId = kvp.Key, skinId = kvp.Value });
                }
            }

            return merged;
        }

        public void SyncStateToCloudModel(PlayerDataModel model)
        {
            if (model == null) return;
            if (model.progressionData == null) model.progressionData = new ProgressionDataRecord();

            CrystalShopSaveState existingCloud = null;
            if (!string.IsNullOrWhiteSpace(model.progressionData.crystalShopStateJson))
            {
                try
                {
                    existingCloud = JsonUtility.FromJson<CrystalShopSaveState>(model.progressionData.crystalShopStateJson);
                }
                catch
                {
                    existingCloud = null;
                }
            }

            CrystalShopSaveState merged = MergeSaveStates(ExportSaveState(), existingCloud);
            model.progressionData.crystalShopStateJson = JsonUtility.ToJson(merged, false);
        }

        public void LoadStateFromCloudModel(PlayerDataModel model)
        {
            if (model?.progressionData == null || string.IsNullOrWhiteSpace(model.progressionData.crystalShopStateJson))
                return;

            try
            {
                var cloudState = JsonUtility.FromJson<CrystalShopSaveState>(model.progressionData.crystalShopStateJson);
                if (cloudState != null)
                {
                    ImportSaveState(cloudState, replace: false);
                    SaveStateToLocal();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CrystalShopManager] Failed to parse cloud shop state: {ex.Message}");
            }
        }

        public void SaveStateToLocal()
        {
            try
            {
                string key = SaveManager.GetScopedKey(LocalSaveKey);
                PlayerPrefs.SetString(key, JsonUtility.ToJson(ExportSaveState(), false));
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CrystalShopManager] Failed to save shop state locally: {ex.Message}");
            }
        }

        public void LoadStateFromLocal()
        {
            try
            {
                string key = SaveManager.GetScopedKey(LocalSaveKey);
                if (!PlayerPrefs.HasKey(key)) return;
                string json = PlayerPrefs.GetString(key, string.Empty);
                if (string.IsNullOrEmpty(json)) return;
                var state = JsonUtility.FromJson<CrystalShopSaveState>(json);
                if (state != null)
                {
                    ImportSaveState(state, replace: false);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CrystalShopManager] Failed to load shop state locally: {ex.Message}");
            }
        }

        public void ResetStateForTests()
        {
            starterPackPurchased = false;
            starterPackPurchasedAtUtc = string.Empty;
            ownedSkinIds.Clear();
            equippedSkinsByUnit.Clear();
            goldBoosterExpiresAtUtcUnix = 0;
            soulBoosterExpiresAtUtcUnix = 0;
            isProcessingPurchase = false;
            PlayerPrefs.DeleteKey(SaveManager.GetScopedKey(LocalSaveKey));
            PlayerPrefs.Save();
            OnStateChanged?.Invoke();
        }

        // =====================================================================
        // BALANCE HELPERS
        // =====================================================================

        public int GetCurrentCrystalBalance()
        {
            if (CrystalManager.Instance != null) return Mathf.Max(0, CrystalManager.Instance.CrystalBalance);
            if (CurrencyManager.Instance != null) return Mathf.Max(0, CurrencyManager.Instance.Crystal);
            if (PlayerDatabaseManager.Instance?.CurrentData?.currencyData != null)
                return Mathf.Max(0, PlayerDatabaseManager.Instance.CurrentData.currencyData.crystalBalance);
            return 0;
        }

        public int GetCurrentGoldBalance()
        {
            if (CurrencyManager.Instance != null) return Mathf.Max(0, CurrencyManager.Instance.Gold);
            if (SaveManager.TryGetSharedCurrency(out int sharedGold, out _, out _))
                return Mathf.Max(0, sharedGold);
            if (SaveManager.TryPeekModeSave(SaveManager.ActiveSaveMode, out DungeonSaveData modeSave) && modeSave != null)
                return Mathf.Max(0, modeSave.gold);
            return 1000;
        }

        public int GetCurrentSoulBalance()
        {
            if (CurrencyManager.Instance != null) return Mathf.Max(0, CurrencyManager.Instance.Soul);
            if (SaveManager.TryGetSharedCurrency(out _, out int sharedSoul, out _))
                return Mathf.Max(0, sharedSoul);
            if (SaveManager.TryPeekModeSave(SaveManager.ActiveSaveMode, out DungeonSaveData modeSave) && modeSave != null)
                return Mathf.Max(0, modeSave.soul);
            return 200;
        }

        // =====================================================================
        // INTERNAL TRANSACTION HELPERS
        // =====================================================================

        private async Task<bool> TryDeductCrystalsAsync(int amount, string reason)
        {
            if (amount <= 0) return false;

            CrystalManager crystalMgr = CrystalManager.Instance ?? FindAnyObjectByType<CrystalManager>();
            if (crystalMgr != null)
            {
                return await crystalMgr.TrySpendCrystalAsync(amount, reason);
            }

            if (CurrencyManager.Instance != null)
            {
                return CurrencyManager.Instance.TrySpend(0, 0, amount, out _, reason);
            }

            return false;
        }

        private bool TryGrantGoldAndSoul(int goldAmount, int soulAmount, out string error)
        {
            if (goldAmount < 0 || soulAmount < 0)
            {
                error = "Reward amounts cannot be negative.";
                return false;
            }
            if (goldAmount == 0 && soulAmount == 0)
            {
                error = string.Empty;
                return true;
            }

            if (CurrencyManager.Instance != null)
            {
                return CurrencyManager.Instance.TryAdd(goldAmount, soulAmount, 0, out error);
            }

            // In ShopScene where CurrencyManager may not be active, persist directly to active mode save
            if (SaveManager.AddCurrencyToActiveModeSave(goldAmount, soulAmount))
            {
                error = string.Empty;
                return true;
            }

            error = "Failed to save granted resources.";
            return false;
        }

        private void RefundCrystalsOnFailure(int amount)
        {
            if (amount <= 0) return;
            CrystalManager crystalMgr = CrystalManager.Instance ?? FindAnyObjectByType<CrystalManager>();
            if (crystalMgr != null)
            {
                crystalMgr.CreditVerifiedPurchaseCrystals(amount);
            }
            else if (CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.TryApplyDelta(0, 0, amount, out _);
            }
        }

        private void PersistStateAfterMutation()
        {
            SaveStateToLocal();

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.SaveGame();
            }
            else if (PlayerDatabaseManager.Instance?.CurrentData != null)
            {
                SyncStateToCloudModel(PlayerDatabaseManager.Instance.CurrentData);
                PlayerDatabaseManager.Instance.RequestAutoSave(captureFromGameSystems: false);
            }
        }

        private CrystalShopPurchaseResult EmitPurchaseResult(bool success, string productId, string message)
        {
            var result = new CrystalShopPurchaseResult
            {
                Success = success,
                ProductId = productId ?? string.Empty,
                Message = message ?? string.Empty,
                RemainingCrystals = GetCurrentCrystalBalance(),
                NewGold = GetCurrentGoldBalance(),
                NewSoul = GetCurrentSoulBalance()
            };
            OnPurchaseCompleted?.Invoke(result);
            return result;
        }

        // =====================================================================
        // CATALOG CONSTRUCTION (DATA-DRIVEN FROM EXISTING DATABASES)
        // =====================================================================

        private void EnsureDatabasesLoaded()
        {
            if (bossDatabase == null)
                bossDatabase = Resources.Load<BossDatabase>("DreamDungeon/BossDatabase");
            if (monsterDatabase == null)
                monsterDatabase = Resources.Load<MonsterDatabase>("DreamDungeon/MonsterDatabase")
                                  ?? Resources.Load<MonsterDatabase>("MonsterDatabase");
        }

        private void BuildCatalogIfNeeded()
        {
            if (catalogBuilt) return;
            EnsureDatabasesLoaded();

            exchangePacks.Clear();
            monsterSkins.Clear();
            resourceBoosters.Clear();

            var uiAssets = DreamDungeonUIAssetDatabase.Load();
            Sprite goldIcon = uiAssets != null ? uiAssets.iconGemGold : null;
            Sprite soulIcon = uiAssets != null ? uiAssets.iconGemPurple : null;
            Sprite chestIcon = uiAssets != null ? uiAssets.decorTreasureChest : goldIcon;
            Sprite amberIcon = uiAssets != null ? uiAssets.iconGemAmber : goldIcon;
            Sprite blueIcon = uiAssets != null ? uiAssets.iconGemBlue : soulIcon;

            // -----------------------------------------------------------------
            // SYSTEM A: RESOURCE EXCHANGE (EXACT 6 PACKS)
            // -----------------------------------------------------------------
            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_gold_small",
                displayName = "Gold Small Pack",
                description = "Exchange 10 Crystals for 1,000 Gold to expand rooms and build defenses.",
                resourceType = ResourceExchangeType.Gold,
                crystalCost = 10,
                rewardAmount = 1000,
                badgeLabel = "GOLD",
                icon = goldIcon,
                accentColor = new Color(0.95f, 0.76f, 0.24f, 1f)
            });

            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_gold_medium",
                displayName = "Gold Medium Pack",
                description = "Exchange 40 Crystals for 5,000 Gold (+25% bonus value).",
                resourceType = ResourceExchangeType.Gold,
                crystalCost = 40,
                rewardAmount = 5000,
                badgeLabel = "+25% VALUE",
                icon = goldIcon,
                accentColor = new Color(0.98f, 0.80f, 0.28f, 1f)
            });

            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_gold_large",
                displayName = "Gold Large Pack",
                description = "Exchange 100 Crystals for 15,000 Gold (+50% bonus value).",
                resourceType = ResourceExchangeType.Gold,
                crystalCost = 100,
                rewardAmount = 15000,
                badgeLabel = "BEST GOLD VALUE",
                icon = goldIcon,
                accentColor = new Color(1.00f, 0.84f, 0.32f, 1f)
            });

            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_soul_small",
                displayName = "Soul Small Pack",
                description = "Exchange 20 Crystals for 50 Soul to empower dungeon upgrades.",
                resourceType = ResourceExchangeType.Soul,
                crystalCost = 20,
                rewardAmount = 50,
                badgeLabel = "SOUL",
                icon = soulIcon,
                accentColor = new Color(0.56f, 0.78f, 1.00f, 1f)
            });

            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_soul_medium",
                displayName = "Soul Medium Pack",
                description = "Exchange 60 Crystals for 200 Soul (+33% bonus value).",
                resourceType = ResourceExchangeType.Soul,
                crystalCost = 60,
                rewardAmount = 200,
                badgeLabel = "+33% VALUE",
                icon = soulIcon,
                accentColor = new Color(0.64f, 0.70f, 1.00f, 1f)
            });

            exchangePacks.Add(new ResourceExchangePackData
            {
                productId = "exchange_soul_large",
                displayName = "Soul Large Pack",
                description = "Exchange 120 Crystals for 500 Soul (+67% bonus value).",
                resourceType = ResourceExchangeType.Soul,
                crystalCost = 120,
                rewardAmount = 500,
                badgeLabel = "BEST SOUL VALUE",
                icon = soulIcon,
                accentColor = new Color(0.76f, 0.56f, 1.00f, 1f)
            });

            // -----------------------------------------------------------------
            // SYSTEM B: STARTER PACK (ONE-TIME MOCK IAP)
            // -----------------------------------------------------------------
            starterPackDefinition = new StarterPackDefinition
            {
                productId = StarterPackProductId,
                displayName = "Starter Pack",
                description = "One-time new player Mock IAP bundle with 300 Crystals, 5,000 Gold, 200 Soul, and the exclusive Ember Cave Dragon cosmetic skin.",
                displayPrice = "THB 99",
                crystalReward = 300,
                goldReward = 5000,
                soulReward = 200,
                bonusSkinId = StarterBonusSkinId,
                bonusSkinName = "Cave Dragon — Ember Skin",
                icon = chestIcon,
                accentColor = new Color(1.00f, 0.62f, 0.20f, 1f)
            };

            // -----------------------------------------------------------------
            // SYSTEM C: EXCLUSIVE MONSTER SKINS (COSMETIC ONLY — ZERO STAT CHANGES)
            // -----------------------------------------------------------------
            Sprite caveDragonSprite = ResolveBossSprite("cave_dragon", uiAssets != null ? uiAssets.decorSkullEmblem : null);
            Sprite lichKingSprite = ResolveBossSprite("lich_king", uiAssets != null ? uiAssets.decorSkullEmblem : null);
            Sprite goblinSprite = ResolveMonsterSprite("goblin", uiAssets != null ? uiAssets.iconGoblin : null);
            Sprite slimeSprite = ResolveMonsterSprite("slime", uiAssets != null ? uiAssets.iconSlime : null);
            Sprite demonSprite = ResolveMonsterSprite("demon", uiAssets != null ? uiAssets.iconSpider : null);
            Sprite golemSprite = ResolveMonsterSprite("crystal_golem", uiAssets != null ? uiAssets.iconGemBlue : null);

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = StarterBonusSkinId,
                targetUnitId = "cave_dragon",
                isBossUnit = true,
                displayName = "Cave Dragon — Ember Skin",
                description = "Exclusive Starter Pack cosmetic appearance with molten ember glow. Visual only — zero stat changes.",
                category = SkinRarityCategory.LimitedEdition,
                crystalCost = 0,
                isStarterPackExclusive = true,
                previewSprite = caveDragonSprite,
                visualTint = new Color(1.00f, 0.56f, 0.22f, 1f),
                auraColor = new Color(1.00f, 0.42f, 0.12f, 0.75f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_cave_dragon_shadow",
                targetUnitId = "cave_dragon",
                isBossUnit = true,
                displayName = "Cave Dragon — Shadow Skin",
                description = "Umbral amethyst scales for Cave Dragon. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.Epic,
                crystalCost = 180,
                isStarterPackExclusive = false,
                previewSprite = caveDragonSprite,
                visualTint = new Color(0.62f, 0.38f, 0.96f, 1f),
                auraColor = new Color(0.50f, 0.20f, 0.90f, 0.70f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_cave_dragon_void",
                targetUnitId = "cave_dragon",
                isBossUnit = true,
                displayName = "Cave Dragon — Void Skin",
                description = "Astral void-infused finish for Cave Dragon. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.Legendary,
                crystalCost = 300,
                isStarterPackExclusive = false,
                previewSprite = caveDragonSprite,
                visualTint = new Color(0.36f, 0.86f, 1.00f, 1f),
                auraColor = new Color(0.22f, 0.72f, 1.00f, 0.75f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_goblin_raider",
                targetUnitId = "goblin",
                isBossUnit = false,
                displayName = "Goblin — Crimson Raider",
                description = "Crimson war-paint cosmetic style for Goblin. Visual only — zero stat changes.",
                category = SkinRarityCategory.Rare,
                crystalCost = 60,
                isStarterPackExclusive = false,
                previewSprite = goblinSprite,
                visualTint = new Color(1.00f, 0.48f, 0.38f, 1f),
                auraColor = new Color(0.95f, 0.35f, 0.25f, 0.60f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_slime_royal",
                targetUnitId = "slime",
                isBossUnit = false,
                displayName = "Slime — Royal Amethyst",
                description = "Shimmering royal purple hue for Slime. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.Rare,
                crystalCost = 60,
                isStarterPackExclusive = false,
                previewSprite = slimeSprite,
                visualTint = new Color(0.84f, 0.46f, 1.00f, 1f),
                auraColor = new Color(0.75f, 0.30f, 1.00f, 0.60f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_demon_infernal",
                targetUnitId = "demon",
                isBossUnit = false,
                displayName = "Demon — Infernal Flame",
                description = "Scorched golden-flame tint for Demon. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.Epic,
                crystalCost = 140,
                isStarterPackExclusive = false,
                previewSprite = demonSprite,
                visualTint = new Color(1.00f, 0.54f, 0.20f, 1f),
                auraColor = new Color(1.00f, 0.40f, 0.10f, 0.70f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_crystal_golem_prism",
                targetUnitId = "crystal_golem",
                isBossUnit = false,
                displayName = "Crystal Golem — Prismatic Core",
                description = "Radiant emerald-cyan refraction for Crystal Golem. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.Legendary,
                crystalCost = 240,
                isStarterPackExclusive = false,
                previewSprite = golemSprite,
                visualTint = new Color(0.40f, 1.00f, 0.85f, 1f),
                auraColor = new Color(0.28f, 0.95f, 0.78f, 0.75f)
            });

            monsterSkins.Add(new MonsterSkinDefinition
            {
                skinId = "skin_lich_king_frostfire",
                targetUnitId = "lich_king",
                isBossUnit = true,
                displayName = "Lich King — Frostfire Sovereign",
                description = "Limited Edition glacial frostfire appearance for Lich King. Cosmetic only — zero stat changes.",
                category = SkinRarityCategory.LimitedEdition,
                crystalCost = 350,
                isStarterPackExclusive = false,
                previewSprite = lichKingSprite,
                visualTint = new Color(0.54f, 0.92f, 1.00f, 1f),
                auraColor = new Color(0.40f, 0.85f, 1.00f, 0.80f)
            });

            // -----------------------------------------------------------------
            // SYSTEM D: RESOURCE BOOSTERS (EXACT 4 BOOSTERS)
            // -----------------------------------------------------------------
            resourceBoosters.Add(new ResourceBoosterDefinition
            {
                productId = "booster_gold_2x_30m",
                displayName = "Gold Booster",
                description = "2x Gold from Raid rewards for 30 minutes. Buying while active extends duration.",
                boosterType = ResourceBoosterType.Gold2x,
                crystalCost = 50,
                multiplier = ActiveBoosterMultiplier,
                durationSeconds = 30 * 60,
                durationLabel = "30 Minutes",
                icon = amberIcon,
                accentColor = new Color(0.98f, 0.78f, 0.24f, 1f)
            });

            resourceBoosters.Add(new ResourceBoosterDefinition
            {
                productId = "booster_gold_2x_2h",
                displayName = "Gold Booster Plus",
                description = "2x Gold from Raid rewards for 2 hours. Buying while active extends duration.",
                boosterType = ResourceBoosterType.Gold2x,
                crystalCost = 120,
                multiplier = ActiveBoosterMultiplier,
                durationSeconds = 2 * 60 * 60,
                durationLabel = "2 Hours",
                icon = goldIcon,
                accentColor = new Color(1.00f, 0.84f, 0.30f, 1f)
            });

            resourceBoosters.Add(new ResourceBoosterDefinition
            {
                productId = "booster_soul_2x_30m",
                displayName = "Soul Booster",
                description = "2x Soul from Raid rewards for 30 minutes. Buying while active extends duration.",
                boosterType = ResourceBoosterType.Soul2x,
                crystalCost = 60,
                multiplier = ActiveBoosterMultiplier,
                durationSeconds = 30 * 60,
                durationLabel = "30 Minutes",
                icon = blueIcon,
                accentColor = new Color(0.56f, 0.82f, 1.00f, 1f)
            });

            resourceBoosters.Add(new ResourceBoosterDefinition
            {
                productId = "booster_soul_2x_2h",
                displayName = "Soul Booster Plus",
                description = "2x Soul from Raid rewards for 2 hours. Buying while active extends duration.",
                boosterType = ResourceBoosterType.Soul2x,
                crystalCost = 150,
                multiplier = ActiveBoosterMultiplier,
                durationSeconds = 2 * 60 * 60,
                durationLabel = "2 Hours",
                icon = soulIcon,
                accentColor = new Color(0.74f, 0.56f, 1.00f, 1f)
            });

            catalogBuilt = true;
        }

        private Sprite ResolveBossSprite(string bossId, Sprite fallback)
        {
            BossData boss = bossDatabase != null ? bossDatabase.GetBoss(bossId) : null;
            return boss != null && boss.bossIcon != null ? boss.bossIcon : fallback;
        }

        private Sprite ResolveMonsterSprite(string monsterId, Sprite fallback)
        {
            MonsterData mon = monsterDatabase != null ? monsterDatabase.FindById(monsterId) : null;
            return mon != null && mon.icon != null ? mon.icon : fallback;
        }
    }
}
