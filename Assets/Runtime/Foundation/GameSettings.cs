using System;
using UnityEngine;

namespace ArrowMaze.Foundation
{
    public enum SettingKind { Music, Sfx, Vibration }

    // AudioManager and Haptics read IsOn. AudioManager also listens to Changed.
    public static class GameSettings
    {
        public static event Action<SettingKind, bool> Changed;

        private static string Key(SettingKind kind) => "ArrowMaze.Settings." + kind;

        public static bool IsOn(SettingKind kind) => PlayerPrefs.GetInt(Key(kind), 1) == 1;

        public static void Set(SettingKind kind, bool on)
        {
            PlayerPrefs.SetInt(Key(kind), on ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke(kind, on);
        }
    }
}
