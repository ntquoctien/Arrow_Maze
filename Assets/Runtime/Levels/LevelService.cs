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
        public bool IsCampaignComplete => IsLevelComplete && CurrentLevelIndex == levelConfig.LevelCount - 1;
        public event Action<int, LevelData> LevelLoaded;

        private void Start()
        {
            if (CurrentLevelIndex < 0 && !LoadLevel(0))
                Debug.LogError("Assign a Level Config with a valid first level.", this);
        }

        public bool LoadLevel(int index)
        {
            if (!levelConfig) return false;
            var data = levelConfig.GetLevelByIndex(index)?.levelDefinition;
            if (!data) return false;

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

        public bool ReloadCurrentLevel() => LoadLevel(CurrentLevelIndex);
        public bool NextLevel() => IsLevelComplete && LoadLevel(CurrentLevelIndex + 1);
    }
}
