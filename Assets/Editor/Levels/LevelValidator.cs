using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public static class LevelValidator
    {
        public static string Validate(LevelData data, out string report)
        {
            report = "";
            if (!data || string.IsNullOrWhiteSpace(data.id)) return "Missing level or ID.";
            var size = data.gridDimensions;
            if (size.x <= 0 || size.y <= 0) return "Invalid grid size.";
            var arrows = data.arrows;
            if (arrows == null || arrows.Count == 0) return "Draw at least one arrow.";
            var owners = new Dictionary<Vector2Int, int>();
            bool Inside(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < size.x && p.y < size.y;

            for (int i = 0; i < arrows.Count; i++)
            {
                var cells = arrows[i]?.occupiedPositions;
                if (cells == null || cells.Count < 2) return $"Arrow {i+1} needs two cells.";
                for (int j = 0; j < cells.Count; j++)
                {
                    var p = cells[j];
                    if (!Inside(p)) return $"Arrow {i+1} outside grid at {p}.";
                    if (!owners.TryAdd(p, i)) return $"Repeated cell {p} in arrow {i+1}.";
                    if (j > 0 && (cells[j-1] - p).sqrMagnitude != 1)
                        return $"Non-adjacent step at {p} in arrow {i+1}.";
                }
            }

            // Remove a whole wave at once. With immutable paths, waves equal dependency depth.
            var remaining = new List<int>();
            for (int i = 0; i < arrows.Count; i++) remaining.Add(i);
            bool Free(int index)
            {
                var path = arrows[index].occupiedPositions;
                var step = path[0] - path[1];
                for (var p = path[0] + step; Inside(p); p += step)
                    if (owners.ContainsKey(p)) return false;
                return true;
            }

            int depth = 0, initial = 0;
            var order = new List<int>();
            while (remaining.Count > 0)
            {
                var wave = remaining.FindAll(Free);
                if (wave.Count == 0) return $"Unsolvable. {remaining.Count} blocked arrows remain.";
                if (depth++ == 0) initial = wave.Count;
                foreach (var i in wave)
                {
                    foreach (var p in arrows[i].occupiedPositions) owners.Remove(p);
                    remaining.Remove(i);
                    order.Add(i + 1);
                }
            }
            report = $"{data.id} | {size.x}x{size.y} | {arrows.Count} arrows | {initial} free | depth {depth}\nSolution: {string.Join(", ", order)}";
            return null;
        }

        public static string CheckConfig(LevelConfigSO config)
        {
            if (!config || config.LevelCount == 0) return "Empty configuration.";
            var ids = new HashSet<string>();
            var reports = new List<string>();
            for (int i = 0; i < config.LevelCount; i++)
            {
                var data = config.GetLevelByIndex(i)?.levelDefinition;
                string error = Validate(data, out string report);
                if (error != null) return $"Entry {i+1}: {error}";
                if (!ids.Add(data.id)) return $"Duplicate ID: {data.id}";
                reports.Add(report);
            }
            return string.Join("\n", reports);
        }

        [MenuItem("Assets/Arrow Maze/Check Level Config", true)]
        private static bool CanCheck() => Selection.activeObject is LevelConfigSO;

        [MenuItem("Assets/Arrow Maze/Check Level Config")]
        private static void Check() => EditorUtility.DisplayDialog("Arrow Maze",
            CheckConfig((LevelConfigSO)Selection.activeObject), "OK");
    }
}
