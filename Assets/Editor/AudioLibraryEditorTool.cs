using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DreamDungeon.Editor
{
    public static class AudioLibraryEditorTool
    {
        [MenuItem("Dream Dungeon/Audio/Validate AudioLibrary (37 Clips)")]
        public static void ValidateAudioLibrary()
        {
            AudioLibrary lib = Resources.Load<AudioLibrary>(AudioLibrary.ResourcesPath);
            if (lib == null)
            {
                Debug.LogError($"[AudioLibraryEditorTool] AudioLibrary not found at Resources/{AudioLibrary.ResourcesPath}.asset");
                return;
            }

            if (lib.ValidateAllClips(out List<string> missing))
            {
                Debug.Log("[AudioLibraryEditorTool] ALL 37 AudioClips are assigned and valid!");
            }
            else
            {
                Debug.LogError($"[AudioLibraryEditorTool] Missing {missing.Count} AudioClips: {string.Join(", ", missing)}");
            }
        }
    }
}
