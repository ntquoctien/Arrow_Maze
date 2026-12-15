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

        // FNV-1a over everything that affects play. Colors are left out, so recoloring keeps a saved board.
        public int ContentHash()
        {
            uint hash = 2166136261;
            void Add(int value) => hash = unchecked((hash ^ (uint)value) * 16777619);
            Add(gridDimensions.x);
            Add(gridDimensions.y);
            foreach (var arrow in arrows)
            {
                Add(arrow.occupiedPositions.Count);
                foreach (var cell in arrow.occupiedPositions) { Add(cell.x); Add(cell.y); }
            }
            return unchecked((int)hash);
        }
    }
}
