using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DreamDungeon
{
    /// <summary>
    /// Central AudioManager for DREAM DUNGEON (Unity 6 / Android).
    /// Supports pooled SFX, dedicated UI channel, crossfading Music & Ambience,
    /// automatic scene music/ambience switching, rate-limiting for rapid combat SFX,
    /// optional AudioMixer routing, and persistent Volume Settings.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const string PrefMasterVol = "DD_Audio_MasterVol";
        private const string PrefMusicVol = "DD_Audio_MusicVol";
        private const string PrefSfxVol = "DD_Audio_SfxVol";
        private const string PrefAmbienceVol = "DD_Audio_AmbienceVol";
        private const string PrefMuted = "DD_Audio_Muted";
        private const string LegacyPrefSound = "DD_Setting_Sound";
        private const string LegacyPrefMusic = "DD_Setting_Music";

        private const int SfxPoolSize = 12;
        private const int UiPoolSize = 3;

        [SerializeField] private AudioLibrary library;

        private readonly List<AudioSource> sfxPool = new List<AudioSource>(SfxPoolSize);
        private readonly List<AudioSource> uiPool = new List<AudioSource>(UiPoolSize);
        private readonly Dictionary<AudioId, float> lastPlayedTime = new Dictionary<AudioId, float>();

        private AudioSource musicSourceA;
        private AudioSource musicSourceB;
        private bool musicUsingA = true;
        private AudioClip currentMusicClip;
        private Coroutine musicFadeCoroutine;

        private AudioSource ambienceSourceA;
        private AudioSource ambienceSourceB;
        private bool ambienceUsingA = true;
        private AudioClip currentAmbienceClip;
        private Coroutine ambienceFadeCoroutine;

        private int sfxPoolCursor;
        private int uiPoolCursor;

        private float masterVolume = 0.85f;
        private float musicVolume = 0.55f;
        private float sfxVolume = 0.85f;
        private float ambienceVolume = 0.45f;
        private bool isMuted;

        public float MasterVolume => masterVolume;
        public float MusicVolume => musicVolume;
        public float SFXVolume => sfxVolume;
        public float AmbienceVolume => ambienceVolume;
        public bool IsMuted => isMuted;
        public AudioLibrary Library => library;

        public event Action OnAudioSettingsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoEnsureOnBoot()
        {
            EnsureInstance();
        }

        public static AudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            AudioManager existing = FindAnyObjectByType<AudioManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            GameObject go = new GameObject("AudioManager");
            return go.AddComponent<AudioManager>();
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

            if (library == null)
            {
                library = Resources.Load<AudioLibrary>(AudioLibrary.ResourcesPath);
            }

            BuildAudioSources();
            LoadVolumeSettings();
            ApplyAllChannelVolumes();

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            ApplyAudioForScene(SceneManager.GetActiveScene().name);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (Instance == this) Instance = null;
        }

        private void BuildAudioSources()
        {
            musicSourceA = CreateChildSource("MusicSource_A", loop: true, library != null ? library.musicGroup : null);
            musicSourceB = CreateChildSource("MusicSource_B", loop: true, library != null ? library.musicGroup : null);

            ambienceSourceA = CreateChildSource("AmbienceSource_A", loop: true, library != null ? library.ambienceGroup : null);
            ambienceSourceB = CreateChildSource("AmbienceSource_B", loop: true, library != null ? library.ambienceGroup : null);

            sfxPool.Clear();
            for (int i = 0; i < SfxPoolSize; i++)
            {
                sfxPool.Add(CreateChildSource($"SFXSource_{i:D2}", loop: false, library != null ? library.sfxGroup : null));
            }

            uiPool.Clear();
            for (int i = 0; i < UiPoolSize; i++)
            {
                uiPool.Add(CreateChildSource($"UISource_{i:D2}", loop: false, library != null ? (library.uiGroup ?? library.sfxGroup) : null));
            }
        }

        private AudioSource CreateChildSource(string childName, bool loop, UnityEngine.Audio.AudioMixerGroup group)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            if (group != null)
            {
                src.outputAudioMixerGroup = group;
            }
            return src;
        }

        // ==================== SCENE AUTO-AUDIO ====================

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyAudioForScene(scene.name);
        }

        public void ApplyAudioForScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName)) return;

            switch (sceneName)
            {
                case "Boot":
                    break;

                case "LoginScene":
                case "MainMenu":
                case "ShopScene":
                    PlayMusic(AudioId.BGM_Main_Menu_Dark_Fantasy, loop: true, fadeSeconds: 0.65f);
                    StopAmbience(0.5f);
                    break;

                case "DungeonEditor":
                    PlayMusic(AudioId.BGM_Dungeon_Builder, loop: true, fadeSeconds: 0.65f);
                    PlayAmbience(AudioId.Ambience_Dungeon_Wind, fadeSeconds: 0.8f);
                    break;

                case "Battle":
                    PlayMusic(AudioId.BGM_Battle_Auto_Combat, loop: true, fadeSeconds: 0.5f);
                    PlayAmbience(AudioId.Ambience_Battlefield, fadeSeconds: 0.6f);
                    break;
            }
        }

        // ==================== PUBLIC PLAYBACK API ====================

        public void PlaySFX(AudioId id, float volumeScale = 1f, float pitchVariance = 0f)
        {
            if (id == AudioId.None || library == null) return;
            if (IsRateLimited(id)) return;

            AudioClip clip = library.GetClip(id);
            if (clip == null) return;

            bool isUi = IsUiAudioId(id);
            PlaySFXClipInternal(clip, isUi, volumeScale * GetBalancedGain(id), pitchVariance);
        }

        public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitchVariance = 0f)
        {
            if (clip == null) return;
            PlaySFXClipInternal(clip, isUi: false, volumeScale, pitchVariance);
        }

        public void PlayUISFX(AudioId id, float volumeScale = 1f)
        {
            if (id == AudioId.UI_Button_Click || id == AudioId.UI_Confirm)
            {
                HapticManager.TriggerLight();
            }
            if (id == AudioId.None || library == null) return;
            if (IsRateLimited(id)) return;
            AudioClip clip = library.GetClip(id);
            if (clip == null) return;
            PlaySFXClipInternal(clip, isUi: true, volumeScale * GetBalancedGain(id), 0f);
        }

        public void PlayMusic(AudioId id, bool loop = true, float fadeSeconds = 0.6f)
        {
            if (id == AudioId.None || library == null) return;
            AudioClip clip = library.GetClip(id);
            if (clip != null) PlayMusic(clip, loop, fadeSeconds);
        }

        public void PlayMusic(AudioClip clip, bool loop = true, float fadeSeconds = 0.6f)
        {
            if (clip == null) return;

            AudioSource active = musicUsingA ? musicSourceA : musicSourceB;
            if (currentMusicClip == clip && active != null && active.isPlaying)
            {
                active.loop = loop;
                return;
            }

            currentMusicClip = clip;
            if (musicFadeCoroutine != null) StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(clip, loop, Mathf.Max(0.05f, fadeSeconds)));
        }

        public void StopMusic(float fadeSeconds = 0.4f)
        {
            currentMusicClip = null;
            if (musicFadeCoroutine != null) StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = StartCoroutine(FadeOutPairRoutine(musicSourceA, musicSourceB, Mathf.Max(0.05f, fadeSeconds)));
        }

        public void PlayAmbience(AudioId id, float fadeSeconds = 0.8f)
        {
            if (id == AudioId.None || library == null) return;
            AudioClip clip = library.GetClip(id);
            if (clip != null) PlayAmbience(clip, fadeSeconds);
        }

        public void PlayAmbience(AudioClip clip, float fadeSeconds = 0.8f)
        {
            if (clip == null) return;

            AudioSource active = ambienceUsingA ? ambienceSourceA : ambienceSourceB;
            if (currentAmbienceClip == clip && active != null && active.isPlaying)
            {
                return;
            }

            currentAmbienceClip = clip;
            if (ambienceFadeCoroutine != null) StopCoroutine(ambienceFadeCoroutine);
            ambienceFadeCoroutine = StartCoroutine(CrossfadeAmbienceRoutine(clip, Mathf.Max(0.05f, fadeSeconds)));
        }

        public void StopAmbience(float fadeSeconds = 0.5f)
        {
            currentAmbienceClip = null;
            if (ambienceFadeCoroutine != null) StopCoroutine(ambienceFadeCoroutine);
            ambienceFadeCoroutine = StartCoroutine(FadeOutPairRoutine(ambienceSourceA, ambienceSourceB, Mathf.Max(0.05f, fadeSeconds)));
        }

        public void PlayBattleResult(bool victory)
        {
            StopAmbience(0.4f);
            PlaySFX(victory ? AudioId.Victory : AudioId.Defeat, 1f);
            PlayMusic(victory ? AudioId.BGM_Victory_Theme : AudioId.BGM_Defeat_Theme, loop: true, fadeSeconds: 0.5f);
        }

        public void PlayTestSound()
        {
            PlayUISFX(AudioId.UI_Confirm, 1f);
        }

        // ==================== VOLUME & MUTE CONTROLS ====================

        public void SetMasterVolume(float value, bool save = true)
        {
            masterVolume = Mathf.Clamp01(value);
            ApplyAllChannelVolumes();
            if (save) SaveVolumeSettings();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetMusicVolume(float value, bool save = true)
        {
            musicVolume = Mathf.Clamp01(value);
            ApplyAllChannelVolumes();
            if (save) SaveVolumeSettings();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetSFXVolume(float value, bool save = true)
        {
            sfxVolume = Mathf.Clamp01(value);
            ApplyAllChannelVolumes();
            if (save) SaveVolumeSettings();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetAmbienceVolume(float value, bool save = true)
        {
            ambienceVolume = Mathf.Clamp01(value);
            ApplyAllChannelVolumes();
            if (save) SaveVolumeSettings();
            OnAudioSettingsChanged?.Invoke();
        }

        public void SetMuted(bool muted, bool save = true)
        {
            isMuted = muted;
            ApplyAllChannelVolumes();
            if (save) SaveVolumeSettings();
            OnAudioSettingsChanged?.Invoke();
        }

        public void ToggleMute(bool save = true)
        {
            SetMuted(!isMuted, save);
        }

        public void ApplyFromGameSettings(GameSettingsRecord settings)
        {
            if (settings == null) return;
            masterVolume = Mathf.Clamp01(settings.masterVolume);
            musicVolume = Mathf.Clamp01(settings.musicVolume);
            sfxVolume = Mathf.Clamp01(settings.sfxVolume);
            ambienceVolume = Mathf.Clamp01(settings.ambienceVolume);
            isMuted = settings.isMuted || (!settings.soundEnabled && !settings.musicEnabled);
            ApplyAllChannelVolumes();
            SaveVolumeSettings(syncToCloud: false);
            OnAudioSettingsChanged?.Invoke();
        }

        public void WriteToGameSettings(GameSettingsRecord settings)
        {
            if (settings == null) return;
            settings.masterVolume = masterVolume;
            settings.musicVolume = musicVolume;
            settings.sfxVolume = sfxVolume;
            settings.ambienceVolume = ambienceVolume;
            settings.isMuted = isMuted;
            settings.soundEnabled = !isMuted && sfxVolume > 0.001f;
            settings.musicEnabled = !isMuted && musicVolume > 0.001f;
        }

        // ==================== INTERNAL HELPERS ====================

        private void PlaySFXClipInternal(AudioClip clip, bool isUi, float volumeScale, float pitchVariance)
        {
            if (isMuted || masterVolume <= 0.0001f || sfxVolume <= 0.0001f) return;

            List<AudioSource> pool = isUi ? uiPool : sfxPool;
            if (pool.Count == 0) return;

            AudioSource chosen = AcquirePooledSource(pool, isUi);
            chosen.pitch = pitchVariance > 0.001f ? 1f + UnityEngine.Random.Range(-pitchVariance, pitchVariance) : 1f;
            float effectiveVol = GetEffectiveSfxVolume() * Mathf.Clamp(volumeScale, 0.05f, 1.25f);
            chosen.volume = effectiveVol;
            chosen.PlayOneShot(clip, 1f);
        }

        private AudioSource AcquirePooledSource(List<AudioSource> pool, bool isUi)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (!pool[i].isPlaying) return pool[i];
            }

            if (isUi)
            {
                uiPoolCursor = (uiPoolCursor + 1) % pool.Count;
                return pool[uiPoolCursor];
            }
            sfxPoolCursor = (sfxPoolCursor + 1) % pool.Count;
            return pool[sfxPoolCursor];
        }

        private bool IsRateLimited(AudioId id)
        {
            float cooldown = id switch
            {
                AudioId.Combat_Sword_Swing => 0.09f,
                AudioId.Combat_Hit => 0.07f,
                AudioId.Combat_Arrow_Shoot => 0.08f,
                AudioId.Combat_Magic_Cast => 0.10f,
                AudioId.Combat_Explosion => 0.08f,
                AudioId.Monster_Death => 0.08f,
                AudioId.Core_Damage => 0.12f,
                AudioId.Currency_Gold_Collect => 0.06f,
                AudioId.Currency_Crystal_Collect => 0.06f,
                AudioId.UI_Button_Click => 0.04f,
                _ => 0.02f
            };

            float now = Time.unscaledTime;
            if (lastPlayedTime.TryGetValue(id, out float prev) && (now - prev) < cooldown)
            {
                return true;
            }
            lastPlayedTime[id] = now;
            return false;
        }

        private static bool IsUiAudioId(AudioId id)
        {
            return id == AudioId.UI_Button_Click ||
                   id == AudioId.UI_Confirm ||
                   id == AudioId.UI_Cancel ||
                   id == AudioId.UI_Popup_Open ||
                   id == AudioId.UI_Popup_Close ||
                   id == AudioId.UI_Error ||
                   id == AudioId.UI_Reward;
        }

        private static float GetBalancedGain(AudioId id)
        {
            return id switch
            {
                AudioId.Combat_Sword_Swing => 0.72f,
                AudioId.Combat_Hit => 0.70f,
                AudioId.Combat_Arrow_Shoot => 0.75f,
                AudioId.Combat_Magic_Cast => 0.78f,
                AudioId.Combat_Explosion => 0.85f,
                AudioId.Monster_Death => 0.78f,
                AudioId.UI_Button_Click => 0.80f,
                _ => 0.95f
            };
        }

        private float GetEffectiveMusicVolume() => isMuted ? 0f : masterVolume * musicVolume;
        private float GetEffectiveSfxVolume() => isMuted ? 0f : masterVolume * sfxVolume;
        private float GetEffectiveAmbienceVolume() => isMuted ? 0f : masterVolume * ambienceVolume;

        private void ApplyAllChannelVolumes()
        {
            AudioListener.volume = isMuted ? 0f : 1f;

            if (library != null && library.audioMixer != null)
            {
                library.audioMixer.SetFloat("MasterVolume", LinearToDb(isMuted ? 0f : masterVolume));
                library.audioMixer.SetFloat("MusicVolume", LinearToDb(musicVolume));
                library.audioMixer.SetFloat("SFXVolume", LinearToDb(sfxVolume));
                library.audioMixer.SetFloat("AmbienceVolume", LinearToDb(ambienceVolume));
                library.audioMixer.SetFloat("UIVolume", LinearToDb(sfxVolume));
            }

            float targetMusic = GetEffectiveMusicVolume();
            AudioSource activeMusic = musicUsingA ? musicSourceA : musicSourceB;
            if (activeMusic != null && activeMusic.isPlaying && musicFadeCoroutine == null)
            {
                activeMusic.volume = targetMusic;
            }

            float targetAmb = GetEffectiveAmbienceVolume();
            AudioSource activeAmb = ambienceUsingA ? ambienceSourceA : ambienceSourceB;
            if (activeAmb != null && activeAmb.isPlaying && ambienceFadeCoroutine == null)
            {
                activeAmb.volume = targetAmb;
            }
        }

        private static float LinearToDb(float linear)
        {
            return linear <= 0.0001f ? -80f : Mathf.Log10(Mathf.Clamp(linear, 0.0001f, 1f)) * 20f;
        }

        private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip, bool loop, float duration)
        {
            AudioSource outgoing = musicUsingA ? musicSourceA : musicSourceB;
            AudioSource incoming = musicUsingA ? musicSourceB : musicSourceA;
            musicUsingA = !musicUsingA;

            incoming.clip = nextClip;
            incoming.loop = loop;
            incoming.volume = 0f;
            incoming.Play();

            float startOutVol = outgoing != null && outgoing.isPlaying ? outgoing.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float targetIn = GetEffectiveMusicVolume();
                incoming.volume = Mathf.Lerp(0f, targetIn, t);
                if (outgoing != null && outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
                }
                yield return null;
            }

            incoming.volume = GetEffectiveMusicVolume();
            if (outgoing != null)
            {
                outgoing.Stop();
                outgoing.volume = 0f;
            }
            musicFadeCoroutine = null;
        }

        private IEnumerator CrossfadeAmbienceRoutine(AudioClip nextClip, float duration)
        {
            AudioSource outgoing = ambienceUsingA ? ambienceSourceA : ambienceSourceB;
            AudioSource incoming = ambienceUsingA ? ambienceSourceB : ambienceSourceA;
            ambienceUsingA = !ambienceUsingA;

            incoming.clip = nextClip;
            incoming.loop = true;
            incoming.volume = 0f;
            incoming.Play();

            float startOutVol = outgoing != null && outgoing.isPlaying ? outgoing.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float targetIn = GetEffectiveAmbienceVolume();
                incoming.volume = Mathf.Lerp(0f, targetIn, t);
                if (outgoing != null && outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
                }
                yield return null;
            }

            incoming.volume = GetEffectiveAmbienceVolume();
            if (outgoing != null)
            {
                outgoing.Stop();
                outgoing.volume = 0f;
            }
            ambienceFadeCoroutine = null;
        }

        private IEnumerator FadeOutPairRoutine(AudioSource a, AudioSource b, float duration)
        {
            float startA = a != null && a.isPlaying ? a.volume : 0f;
            float startB = b != null && b.isPlaying ? b.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (a != null && a.isPlaying) a.volume = Mathf.Lerp(startA, 0f, t);
                if (b != null && b.isPlaying) b.volume = Mathf.Lerp(startB, 0f, t);
                yield return null;
            }
            if (a != null) { a.Stop(); a.volume = 0f; }
            if (b != null) { b.Stop(); b.volume = 0f; }
        }

        private void LoadVolumeSettings()
        {
            masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMasterVol, 0.85f));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusicVol, PlayerPrefs.GetInt(LegacyPrefMusic, 1) == 1 ? 0.55f : 0f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfxVol, PlayerPrefs.GetInt(LegacyPrefSound, 1) == 1 ? 0.85f : 0f));
            ambienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefAmbienceVol, 0.45f));
            isMuted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
        }

        public void SaveVolumeSettings(bool syncToCloud = true)
        {
            PlayerPrefs.SetFloat(PrefMasterVol, masterVolume);
            PlayerPrefs.SetFloat(PrefMusicVol, musicVolume);
            PlayerPrefs.SetFloat(PrefSfxVol, sfxVolume);
            PlayerPrefs.SetFloat(PrefAmbienceVol, ambienceVolume);
            PlayerPrefs.SetInt(PrefMuted, isMuted ? 1 : 0);
            PlayerPrefs.SetInt(LegacyPrefSound, (!isMuted && sfxVolume > 0.001f) ? 1 : 0);
            PlayerPrefs.SetInt(LegacyPrefMusic, (!isMuted && musicVolume > 0.001f) ? 1 : 0);
            PlayerPrefs.Save();

            if (syncToCloud && PlayerDatabaseManager.Instance != null && PlayerDatabaseManager.Instance.CurrentData != null)
            {
                WriteToGameSettings(PlayerDatabaseManager.Instance.CurrentData.settingsData);
                PlayerDatabaseManager.Instance.RequestAutoSave(captureFromGameSystems: false);
            }
        }
    }
}
