using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowMaze.Levels
{
    // Saved as a number, so renaming keeps existing configs. Decides the difficulty label on the gameplay HUD.
    public enum LevelType { VeryEasy, Easy, Normal, Hard, SuperHard }

    [Serializable]
    public sealed class LevelConfig
    {
        public LevelData levelDefinition;
        public LevelType type;
    }

    [CreateAssetMenu(menuName = "Arrow Maze/Level Config")]
    public sealed class LevelConfigSO : ScriptableObject
    {
        public List<LevelConfig> levels = new();
        public int LevelCount => levels.Count;

        public LevelConfig GetLevelByIndex(int index) =>
            index >= 0 && index < LevelCount ? levels[index] : null;
    }
}
