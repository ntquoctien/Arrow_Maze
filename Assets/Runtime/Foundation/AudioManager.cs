using System;
using UnityEngine;

namespace ArrowMaze.Foundation
{
    // Append only: the prefab stores these as numbers.
    public enum Sfx
    {
        UiClick, PopupOpen, ArrowEscape, ArrowBlocked, HeartLost, HeartRestore,
        CountdownTick, LevelWin, LevelLose, CampaignComplete,
        ToggleOn, ToggleOff
    }

    // Lives in Loading, which every run passes through, and survives scene changes.
    // A missing manager or clip is silent, never an error.
    public sealed class AudioManager : MonoBehaviour
    {
        [Serializable]
        private struct Sound
        {
            public Sfx id;
            public AudioClip clip;
            [Range(0, 1)] public float volume;
        }

        [SerializeField] private AudioClip music;
        [SerializeField, Range(0, 1)] private float musicVolume = .45f;
        [SerializeField, Range(0, 1)] private float sfxVolume = 1;
        [SerializeField] private Sound[] sounds;
        [Header("Sources")]
        [SerializeField] private AudioSource musicSource;
        [Tooltip("Clicks and popups. Keeps playing while a scene changes.")]
        [SerializeField] private AudioSource uiSource;
        [Tooltip("Board and result sounds. Cut when the board is left or reloaded.")]
        [SerializeField] private AudioSource gameSource;
        private static AudioManager instance;

        private void Awake()
        {
            if (instance)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            GameSettings.Changed += OnSettingChanged;
            ApplyVolume();
            musicSource.clip = music;
            musicSource.loop = true;
            PlayMusic(GameSettings.IsOn(SettingKind.Music));
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            GameSettings.Changed -= OnSettingChanged;
        }

        // Volume sliders work live in Play Mode.
        private void OnValidate() => ApplyVolume();

        private void ApplyVolume()
        {
            if (musicSource) musicSource.volume = musicVolume;
            if (uiSource) uiSource.volume = sfxVolume;
            if (gameSource) gameSource.volume = sfxVolume;
        }

        private void OnSettingChanged(SettingKind kind, bool on)
        {
            if (kind == SettingKind.Music) PlayMusic(on);
            else if (kind == SettingKind.Sfx && !on)
            {
                uiSource.Stop();
                gameSource.Stop();
            }
        }

        // Pause keeps the position, so turning music back on continues the tune.
        private void PlayMusic(bool on)
        {
            if (!music) return;
            if (!on)
            {
                musicSource.Pause();
                return;
            }
            musicSource.UnPause();
            if (!musicSource.isPlaying) musicSource.Play();
        }

        public static void Play(Sfx id)
        {
            if (!instance || !GameSettings.IsOn(SettingKind.Sfx)) return;
            var source = id is Sfx.UiClick or Sfx.PopupOpen or Sfx.ToggleOn or Sfx.ToggleOff ? instance.uiSource : instance.gameSource;
            foreach (var sound in instance.sounds)
                if (sound.id == id && sound.clip) source.PlayOneShot(sound.clip, sound.volume);
        }

        public static void StopGameSounds()
        {
            if (instance) instance.gameSource.Stop();
        }
    }
}
