#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace DreamDungeon.Editor
{
    /// <summary>
    /// Ensures Assets/Data/MonsterDatabase.asset (Scene-serialized source of truth)
    /// and Assets/Resources/DreamDungeon/MonsterDatabase.asset (Resources.Load fallback)
    /// never drift out of sync.
    /// </summary>
    [InitializeOnLoad]
    public static class MonsterDatabaseSyncValidator
    {
        private const string SourcePath = "Assets/Data/MonsterDatabase.asset";
        private const string ResourcesPath = "Assets/Resources/DreamDungeon/MonsterDatabase.asset";

        static MonsterDatabaseSyncValidator()
        {
            EditorApplication.delayCall += ValidateSyncQuiet;
        }

        private static void ValidateSyncQuiet()
        {
            if (IsInSync(out string message)) return;
            Debug.LogWarning($"[MonsterDatabaseSyncValidator] {message} Use menu 'Dream Dungeon/Validate & Sync MonsterDatabase' to synchronize.");
        }

        [MenuItem("Dream Dungeon/Validate & Sync MonsterDatabase")]
        public static void ValidateAndSyncMenu()
        {
            if (IsInSync(out string msg))
            {
                Debug.Log($"[MonsterDatabaseSyncValidator] OK — {msg}");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<MonsterDatabase>(SourcePath) == null)
            {
                Debug.LogError($"[MonsterDatabaseSyncValidator] Source asset missing at {SourcePath}.");
                return;
            }

            if (AssetDatabase.LoadAssetAtPath<MonsterDatabase>(ResourcesPath) != null)
            {
                AssetDatabase.DeleteAsset(ResourcesPath);
            }

            AssetDatabase.CopyAsset(SourcePath, ResourcesPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[MonsterDatabaseSyncValidator] Synced {SourcePath} -> {ResourcesPath}.");
        }

        public static bool IsInSync(out string message)
        {
            MonsterDatabase src = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(SourcePath);
            MonsterDatabase dst = AssetDatabase.LoadAssetAtPath<MonsterDatabase>(ResourcesPath);
            if (src == null || dst == null)
            {
                message = $"Missing MonsterDatabase asset (Source={src != null}, Resources={dst != null}).";
                return false;
            }

            int srcCount = src.AllMonsters != null ? src.AllMonsters.Count : 0;
            int dstCount = dst.AllMonsters != null ? dst.AllMonsters.Count : 0;
            if (srcCount != dstCount)
            {
                message = $"Entry count mismatch: {SourcePath} ({srcCount}) vs {ResourcesPath} ({dstCount}).";
                return false;
            }

            for (int i = 0; i < srcCount; i++)
            {
                if (src.AllMonsters[i] != dst.AllMonsters[i])
                {
                    string a = src.AllMonsters[i] != null ? src.AllMonsters[i].monsterId : "null";
                    string b = dst.AllMonsters[i] != null ? dst.AllMonsters[i].monsterId : "null";
                    message = $"Entry mismatch at index {i}: '{a}' vs '{b}'.";
                    return false;
                }
            }

            message = $"Both MonsterDatabase assets are in sync ({srcCount} monsters).";
            return true;
        }
    }
}
#endif
