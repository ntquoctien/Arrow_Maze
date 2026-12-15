using ArrowMaze.Levels;
using UnityEngine;
namespace ArrowMaze.Foundation
{
    public static class Progress
    {
        private const string Key = "ArrowMaze.CurrentLevel";
        private const string CompleteKey = "ArrowMaze.CampaignComplete";
        public static int GetIndex(int count) => count > 0 ? Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, count - 1) : -1;
        public static bool IsCampaignComplete => PlayerPrefs.GetInt(CompleteKey, 0) == 1;

        public static void RestartCampaign()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(CompleteKey);
            PlayerPrefs.Save();
        }

        public static bool SaveCompletedLevel(LevelService service)
        {
            if (!service || !service.IsLevelComplete) return false;
            if (service.IsCampaignComplete) PlayerPrefs.SetInt(CompleteKey, 1);
            else PlayerPrefs.SetInt(Key, service.CurrentLevelIndex + 1);
            PlayerPrefs.Save();
            return true;
        }
    }
}

