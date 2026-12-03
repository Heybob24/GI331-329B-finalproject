using System;
using System.Collections.Generic;
using UnityEngine;

namespace DreamDungeon
{
    public enum CrystalShopCategory
    {
        CrystalBundle = 0,
        ResourceExchange = 1,
        StarterPack = 2,
        MonsterSkins = 3,
        ResourceBoosters = 4
    }

    public enum ResourceExchangeType
    {
        Gold = 0,
        Soul = 1
    }

    public enum SkinRarityCategory
    {
        Rare = 0,
        Epic = 1,
        Legendary = 2,
        LimitedEdition = 3
    }

    public enum ResourceBoosterType
    {
        Gold2x = 0,
        Soul2x = 1
    }

    [Serializable]
    public sealed class ResourceExchangePackData
    {
        public string productId;
        public string displayName;
        public string description;
        public ResourceExchangeType resourceType;
        public int crystalCost;
        public int rewardAmount;
        public string badgeLabel;
        public Sprite icon;
        public Color accentColor = new Color(0.95f, 0.78f, 0.28f, 1f);
    }

    [Serializable]
    public sealed class StarterPackDefinition
    {
        public string productId = "starter_pack_new_player";
        public string displayName = "Starter Pack";
        public string description = "One-time Mock IAP new player bundle: 300 Crystals, 5,000 Gold, 200 Soul, and an exclusive Ember Cave Dragon cosmetic skin.";
        public string displayPrice = "THB 99";
        public int crystalReward = 300;
        public int goldReward = 5000;
        public int soulReward = 200;
        public string bonusSkinId = "skin_cave_dragon_ember";
        public string bonusSkinName = "Cave Dragon — Ember Skin";
        public Sprite icon;
        public Color accentColor = new Color(1.00f, 0.62f, 0.20f, 1f);
    }

    [Serializable]
    public sealed class MonsterSkinDefinition
    {
        public string skinId;
        public string targetUnitId;
        public bool isBossUnit;
        public string displayName;
        public string description;
        public SkinRarityCategory category;
        public int crystalCost;
        public bool isStarterPackExclusive;
        public Sprite previewSprite;
        public Color visualTint = Color.white;
        public Color auraColor = Color.clear;

        public string GetCategoryDisplayLabel()
        {
            return category switch
            {
                SkinRarityCategory.Rare => "Rare Skin",
                SkinRarityCategory.Epic => "Epic Skin",
                SkinRarityCategory.Legendary => "Legendary Skin",
                SkinRarityCategory.LimitedEdition => "Limited Edition Skin",
                _ => "Skin"
            };
        }

        public Color GetCategoryColor()
        {
            return category switch
            {
                SkinRarityCategory.Rare => new Color(0.32f, 0.70f, 1.00f, 1f),
                SkinRarityCategory.Epic => new Color(0.76f, 0.42f, 1.00f, 1f),
                SkinRarityCategory.Legendary => new Color(1.00f, 0.74f, 0.22f, 1f),
                SkinRarityCategory.LimitedEdition => new Color(1.00f, 0.42f, 0.42f, 1f),
                _ => Color.white
            };
        }
    }

    [Serializable]
    public sealed class ResourceBoosterDefinition
    {
        public string productId;
        public string displayName;
        public string description;
        public ResourceBoosterType boosterType;
        public int crystalCost;
        public float multiplier = 2.0f;
        public int durationSeconds;
        public string durationLabel;
        public Sprite icon;
        public Color accentColor = new Color(0.98f, 0.78f, 0.25f, 1f);
    }

    public struct CrystalShopPurchaseResult
    {
        public bool Success;
        public string ProductId;
        public string Message;
        public int RemainingCrystals;
        public int NewGold;
        public int NewSoul;
    }

    [Serializable]
    public sealed class EquippedSkinEntry
    {
        public string unitId = string.Empty;
        public string skinId = string.Empty;
    }

    [Serializable]
    public sealed class CrystalShopSaveState
    {
        public int saveVersion = 2;
        public bool starterPackPurchased = false;
        public string starterPackPurchasedAtUtc = string.Empty;
        public List<string> ownedSkinIds = new List<string>();
        public List<EquippedSkinEntry> equippedSkins = new List<EquippedSkinEntry>();
        public long goldBoosterExpiresAtUtcUnix = 0;
        public long soulBoosterExpiresAtUtcUnix = 0;
    }
}
