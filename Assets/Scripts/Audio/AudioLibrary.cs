using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DreamDungeon
{
    public enum AudioId
    {
        None = 0,

        // UI (7)
        UI_Button_Click,
        UI_Confirm,
        UI_Cancel,
        UI_Popup_Open,
        UI_Popup_Close,
        UI_Error,
        UI_Reward,

        // Dungeon Builder (5)
        Build_Room_Place,
        Build_Path_Place,
        Build_Remove,
        Build_Rotate,
        Build_Invalid,

        // Battle System (9)
        Combat_Sword_Swing,
        Combat_Hit,
        Combat_Magic_Cast,
        Combat_Arrow_Shoot,
        Combat_Explosion,
        Monster_Death,
        Trap_Trigger,
        Core_Damage,
        Wave_Start,

        // Battle Result (2)
        Victory,
        Defeat,

        // Currency / Shop / Quest (5)
        Currency_Crystal_Collect,
        Currency_Gold_Collect,
        Shop_Purchase_Success,
        Shop_Purchase_Failed,
        Quest_Complete,

        // Background Music (5)
        BGM_Main_Menu_Dark_Fantasy,
        BGM_Dungeon_Builder,
        BGM_Battle_Auto_Combat,
        BGM_Victory_Theme,
        BGM_Defeat_Theme,

        // Ambient Sounds (4)
        Ambience_Dungeon_Wind,
        Ambience_Cave_Drone,
        Ambience_Magic_Portal,
        Ambience_Battlefield
    }

    [CreateAssetMenu(fileName = "AudioLibrary", menuName = "Dream Dungeon/Audio/Audio Library")]
    public sealed class AudioLibrary : ScriptableObject
    {
        public const string ResourcesPath = "DreamDungeon/AudioLibrary";

        [Header("Optional AudioMixer Routing (Music / SFX / Ambience / UI)")]
        public AudioMixer audioMixer;
        public AudioMixerGroup musicGroup;
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup ambienceGroup;
        public AudioMixerGroup uiGroup;

        [Header("UI SFX (7)")]
        public AudioClip uiButtonClick;
        public AudioClip uiConfirm;
        public AudioClip uiCancel;
        public AudioClip uiPopupOpen;
        public AudioClip uiPopupClose;
        public AudioClip uiError;
        public AudioClip uiReward;

        [Header("Dungeon Builder SFX (5)")]
        public AudioClip buildRoomPlace;
        public AudioClip buildPathPlace;
        public AudioClip buildRemove;
        public AudioClip buildRotate;
        public AudioClip buildInvalid;

        [Header("Battle SFX (9)")]
        public AudioClip combatSwordSwing;
        public AudioClip combatHit;
        public AudioClip combatMagicCast;
        public AudioClip combatArrowShoot;
        public AudioClip combatExplosion;
        public AudioClip monsterDeath;
        public AudioClip trapTrigger;
        public AudioClip coreDamage;
        public AudioClip waveStart;

        [Header("Battle Result SFX (2)")]
        public AudioClip victory;
        public AudioClip defeat;

        [Header("Currency / Shop / Quest SFX (5)")]
        public AudioClip currencyCrystalCollect;
        public AudioClip currencyGoldCollect;
        public AudioClip shopPurchaseSuccess;
        public AudioClip shopPurchaseFailed;
        public AudioClip questComplete;

        [Header("Background Music (5)")]
        public AudioClip bgmMainMenu;
        public AudioClip bgmDungeonBuilder;
        public AudioClip bgmBattleAutoCombat;
        public AudioClip bgmVictoryTheme;
        public AudioClip bgmDefeatTheme;

        [Header("Ambient Sounds (4)")]
        public AudioClip ambienceDungeonWind;
        public AudioClip ambienceCaveDrone;
        public AudioClip ambienceMagicPortal;
        public AudioClip ambienceBattlefield;

        public AudioClip GetClip(AudioId id)
        {
            return id switch
            {
                AudioId.UI_Button_Click => uiButtonClick,
                AudioId.UI_Confirm => uiConfirm,
                AudioId.UI_Cancel => uiCancel,
                AudioId.UI_Popup_Open => uiPopupOpen,
                AudioId.UI_Popup_Close => uiPopupClose,
                AudioId.UI_Error => uiError,
                AudioId.UI_Reward => uiReward,

                AudioId.Build_Room_Place => buildRoomPlace,
                AudioId.Build_Path_Place => buildPathPlace,
                AudioId.Build_Remove => buildRemove,
                AudioId.Build_Rotate => buildRotate,
                AudioId.Build_Invalid => buildInvalid,

                AudioId.Combat_Sword_Swing => combatSwordSwing,
                AudioId.Combat_Hit => combatHit,
                AudioId.Combat_Magic_Cast => combatMagicCast,
                AudioId.Combat_Arrow_Shoot => combatArrowShoot,
                AudioId.Combat_Explosion => combatExplosion,
                AudioId.Monster_Death => monsterDeath,
                AudioId.Trap_Trigger => trapTrigger,
                AudioId.Core_Damage => coreDamage,
                AudioId.Wave_Start => waveStart,

                AudioId.Victory => victory,
                AudioId.Defeat => defeat,

                AudioId.Currency_Crystal_Collect => currencyCrystalCollect,
                AudioId.Currency_Gold_Collect => currencyGoldCollect,
                AudioId.Shop_Purchase_Success => shopPurchaseSuccess,
                AudioId.Shop_Purchase_Failed => shopPurchaseFailed,
                AudioId.Quest_Complete => questComplete,

                AudioId.BGM_Main_Menu_Dark_Fantasy => bgmMainMenu,
                AudioId.BGM_Dungeon_Builder => bgmDungeonBuilder,
                AudioId.BGM_Battle_Auto_Combat => bgmBattleAutoCombat,
                AudioId.BGM_Victory_Theme => bgmVictoryTheme,
                AudioId.BGM_Defeat_Theme => bgmDefeatTheme,

                AudioId.Ambience_Dungeon_Wind => ambienceDungeonWind,
                AudioId.Ambience_Cave_Drone => ambienceCaveDrone,
                AudioId.Ambience_Magic_Portal => ambienceMagicPortal,
                AudioId.Ambience_Battlefield => ambienceBattlefield,

                _ => null
            };
        }

        public bool ValidateAllClips(out List<string> missingIds)
        {
            missingIds = new List<string>();
            foreach (AudioId id in System.Enum.GetValues(typeof(AudioId)))
            {
                if (id == AudioId.None) continue;
                if (GetClip(id) == null)
                {
                    missingIds.Add(id.ToString());
                }
            }
            return missingIds.Count == 0;
        }
    }
}
