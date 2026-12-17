using System;
using UnityEngine;

namespace ArrowMaze.Levels
{
    [DisallowMultipleComponent]
    public sealed class LevelService : MonoBehaviour
    {
        [SerializeField] private LevelConfigSO levelConfig;
        public int CurrentLevelIndex { get; private set; } = -1;
        public LevelData CurrentLevel { get; private set; }
        public bool IsLevelComplete { get; private set; }
        // False for a level loaded directly. Such a level has no next one, and its result is never saved.
        public bool IsCampaignLevel => CurrentLevelIndex >= 0;
        public bool IsCampaignComplete => IsLevelComplete && IsCampaignLevel && CurrentLevelIndex == levelConfig.LevelCount - 1;
        // Difficulty set in LevelConfig. Null for a level loaded outside the campaign.
        public LevelType? CurrentLevelType => IsCampaignLevel ? levelConfig.GetLevelByIndex(CurrentLevelIndex)?.type : null;
        public LevelData NextLevelData => levelConfig.GetLevelByIndex(CurrentLevelIndex + 1)?.levelDefinition;
        public event Action<int, LevelData> LevelLoaded;

        public bool LoadLevel(int index)
        {
            if (!levelConfig) return false;
            var data = levelConfig.GetLevelByIndex(index)?.levelDefinition;
            return data && Load(index, data);
        }

        // Plays a level outside the campaign.
        public bool LoadLevel(LevelData data) => data && Load(-1, data);

        private bool Load(int index, LevelData data)
        {
            CurrentLevelIndex = index;
            CurrentLevel = data;
            IsLevelComplete = false;
            LevelLoaded?.Invoke(index, data);
            return true;
        }

        public void CompleteLevel()
        {
            if (CurrentLevel) IsLevelComplete = true;
        }

        public bool ReloadCurrentLevel() => IsCampaignLevel ? LoadLevel(CurrentLevelIndex) : LoadLevel(CurrentLevel);
        public bool NextLevel() => IsLevelComplete && IsCampaignLevel && LoadLevel(CurrentLevelIndex + 1);
    }
}
