using UnityEngine;

namespace DreamDungeon
{
    public struct BattleRewardResult
    {
        public bool Won;
        public int WaveReached;
        public int DefeatedCount;
        public int Gold;
        public int Soul;
        public int Exp;

        public BattleRewardResult(bool won, int waveReached, int defeated, int gold, int soul, int exp)
        {
            Won = won;
            WaveReached = waveReached;
            DefeatedCount = defeated;
            Gold = System.Math.Max(0, gold);
            Soul = System.Math.Max(0, soul);
            Exp = System.Math.Max(0, exp);
        }
    }

    public static class BattleRewardCalculator
    {
        public const float TreasureRoomGoldBonusPerLevel = 0.05f;
        public const int TreasureRoomMaxBonusLevel = 5;
        public const float MaxTreasureRoomGoldBonusRate = 1.0f; // +100% total cap across placed Treasure Rooms

        /// <summary>
        /// Returns the Gold reward bonus rate for a single placed Treasure Room at the given upgrade level.
        /// Lv1: +5%, Lv2: +10%, Lv3: +15%, Lv4: +20%, Lv5: +25%.
        /// </summary>
        public static float GetTreasureRoomGoldBonusRateForLevel(int roomLevel)
        {
            int clampedLevel = Mathf.Clamp(roomLevel, 1, TreasureRoomMaxBonusLevel);
            return clampedLevel * TreasureRoomGoldBonusPerLevel;
        }

        /// <summary>
        /// Calculates the total additive Gold reward bonus rate from all placed Treasure Rooms in the layout,
        /// clamped to MaxTreasureRoomGoldBonusRate (+100%).
        /// </summary>
        public static float CalculateTreasureRoomGoldBonusRate(DungeonLayoutData layout)
        {
            return CalculateTreasureRoomGoldBonusRate(layout, out _);
        }

        /// <summary>
        /// Calculates the total additive Gold reward bonus rate and counts valid placed Treasure Rooms.
        /// </summary>
        public static float CalculateTreasureRoomGoldBonusRate(DungeonLayoutData layout, out int placedTreasureRoomCount)
        {
            placedTreasureRoomCount = 0;
            if (layout == null || layout.rooms == null || layout.rooms.Count == 0)
            {
                return 0f;
            }

            float totalRate = 0f;
            for (int i = 0; i < layout.rooms.Count; i++)
            {
                DungeonRoomInstanceData room = layout.rooms[i];
                if (room == null || !room.isPlaced || room.roomType != DungeonRoomType.TreasureRoom)
                {
                    continue;
                }

                placedTreasureRoomCount++;
                totalRate += GetTreasureRoomGoldBonusRateForLevel(room.upgradeLevel);
            }

            return Mathf.Clamp(totalRate, 0f, MaxTreasureRoomGoldBonusRate);
        }

        /// <summary>
        /// Applies Treasure Room Gold bonus and active Gold Booster multiplier once each without double-counting.
        /// </summary>
        public static int ComputeGoldWithTreasureAndBooster(
            int baseGold,
            float treasureBonusRate,
            float boosterMultiplier,
            out int treasureBonusGold,
            out int boosterBonusGold)
        {
            int safeBase = Mathf.Max(0, baseGold);
            float clampedRate = Mathf.Clamp(treasureBonusRate, 0f, MaxTreasureRoomGoldBonusRate);
            treasureBonusGold = Mathf.RoundToInt(safeBase * clampedRate);
            int afterTreasure = safeBase + treasureBonusGold;
            float safeBooster = Mathf.Max(1.0f, boosterMultiplier);
            int finalGold = Mathf.RoundToInt(afterTreasure * safeBooster);
            boosterBonusGold = Mathf.Max(0, finalGold - afterTreasure);
            return finalGold;
        }

        public static BattleRewardResult Calculate(bool victory, int waveReached, int defeatedCount, BattleConfiguration config)
        {
            return Calculate(victory, waveReached, defeatedCount, config, 1.0f, 1.0f, 0);
        }

        public static BattleRewardResult Calculate(bool victory, int waveReached, int defeatedCount, BattleConfiguration config, float goldMultiplier, float soulMultiplier, int bossesDefeated)
        {
            int baseGold = 0;
            int baseSoul = 0;
            int baseExp = 0;

            if (config == null)
            {
                baseGold = defeatedCount * (victory ? 10 : 5) + (victory ? 100 : 0);
                baseSoul = defeatedCount * (victory ? 2 : 1) + (victory ? 20 : 0);
                baseExp = victory ? 100 : 0;
            }
            else
            {
                baseGold = defeatedCount * (victory ? config.goldPerDefeatedAdventurer : config.defeatGoldPerDefeated);
                baseSoul = defeatedCount * (victory ? config.soulPerDefeatedAdventurer : config.defeatSoulPerDefeated);
                baseExp = victory ? config.victoryBonusExp : 0;

                if (victory)
                {
                    baseGold += config.victoryBonusGold;
                    baseSoul += config.victoryBonusSoul;
                }
            }

            // Milestone 6: 5 EXP per adventurer defeated + 20 EXP per wave cleared + 100 EXP victory bonus + 300 EXP per boss
            int progressionExp = (defeatedCount * 5) + (waveReached * 20) + (victory ? 100 : 0) + (bossesDefeated * 300);
            int exp = Mathf.Max(baseExp, progressionExp);

            int finalGold = Mathf.RoundToInt(baseGold * Mathf.Max(1.0f, goldMultiplier));
            int finalSoul = Mathf.RoundToInt(baseSoul * Mathf.Max(1.0f, soulMultiplier));

            return new BattleRewardResult(victory, waveReached, defeatedCount, finalGold, finalSoul, exp);
        }
    }
}
