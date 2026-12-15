using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowMaze.Levels
{
    [Serializable]
    public sealed class ArrowDefinition
    {
        // Head first. The first two cells also define the exit direction.
        public List<Vector2Int> occupiedPositions = new();
        public Color arrowColor = new Color(0.08f, 0.35f, 0.68f);
    }

    [CreateAssetMenu(menuName = "Arrow Maze/Level Data")]
    public sealed class LevelData : ScriptableObject
    {
        public string id;
        public Vector2Int gridDimensions = new(5, 5);
        public List<ArrowDefinition> arrows = new();
    }
}
