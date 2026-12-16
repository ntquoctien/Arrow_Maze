using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Editor only. LevelData.ContentHash stays the key for saved boards.
    public static class LevelDuplicates
    {
        public const string PoolFolder = "Assets/Levels/Pool";

        // Equal keys mean the same board, up to rotation and reflection. ID, colors and arrow order do not count.
        // The key is the full geometry, not a hash, so it cannot collide. The level must have valid geometry.
        public static string CanonicalKey(LevelData data)
        {
            string best = null;
            for (int t = 0; t < 8; t++)
            {
                var key = Encode(data, t);
                if (best == null || string.CompareOrdinal(key, best) < 0) best = key;
            }
            return best;
        }

        // Key to asset path. A generator starts from this and calls TryAdd for each new board in its batch.
        public static Dictionary<string, string> LoadKeys(string folder = PoolFolder)
        {
            var keys = new Dictionary<string, string>();
            foreach (var guid in AssetDatabase.FindAssets("t:LevelData", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
                if (LevelAnalyzer.Analyze(data).IsGeometryValid) keys.TryAdd(CanonicalKey(data), path);
            }
            return keys;
        }

        // Bits of t: 1 mirrors x, 2 mirrors y, 4 swaps the axes. Together they give all eight symmetries.
        private static string Encode(LevelData data, int t)
        {
            int w = data.gridDimensions.x, h = data.gridDimensions.y;
            string Cell(Vector2Int p)
            {
                int x = (t & 1) != 0 ? w - 1 - p.x : p.x;
                int y = (t & 2) != 0 ? h - 1 - p.y : p.y;
                return (t & 4) != 0 ? $"{y},{x}" : $"{x},{y}";
            }
            var paths = data.arrows.Select(a => string.Join(" ", a.occupiedPositions.Select(Cell)))
                .OrderBy(s => s, StringComparer.Ordinal);
            return ((t & 4) != 0 ? $"{h}x{w}|" : $"{w}x{h}|") + string.Join("|", paths);
        }
    }
}
