using System.Collections.Generic;
using UnityEditor;

namespace ArrowMaze.Levels.Editor
{
    public static class LevelValidator
    {
        public static string Validate(LevelData data, out string report)
        {
            report = "";
            if (!data || string.IsNullOrWhiteSpace(data.id)) return "Thiếu level hoặc thiếu tên (ID).";
            var result = LevelAnalyzer.Analyze(data);
            if (!result.IsGeometryValid) return result.ValidationErrors[0];
            if (!result.IsSolvable) return string.Join(" ", result.ValidationErrors);
            report = $"{data.id} | {data.gridDimensions.x}x{data.gridDimensions.y} | {result.ArrowCount} mũi tên | {result.InitialFreeCount} đi được ngay | {result.DependencyDepth} lớp phụ thuộc\nThứ tự giải: {string.Join(", ", result.SolutionOrder.ConvertAll(i => i + 1))}";
            return null;
        }

        public static string CheckConfig(LevelConfigSO config)
        {
            if (!config || config.LevelCount == 0) return "LevelConfig đang trống.";
            var ids = new HashSet<string>();
            var reports = new List<string>();
            for (int i = 0; i < config.LevelCount; i++)
            {
                var data = config.GetLevelByIndex(i)?.levelDefinition;
                string error = Validate(data, out string report);
                if (error != null) return $"Mục {i+1}: {error}";
                if (!ids.Add(data.id)) return $"Mục {i+1} bị lặp level: {data.id}";
                reports.Add(report);
            }
            return string.Join("\n", reports);
        }

        [MenuItem("Assets/Arrow Maze/Kiểm tra LevelConfig", true)]
        private static bool CanCheck() => Selection.activeObject is LevelConfigSO;

        [MenuItem("Assets/Arrow Maze/Kiểm tra LevelConfig")]
        private static void Check() => EditorUtility.DisplayDialog("Arrow Maze",
            CheckConfig((LevelConfigSO)Selection.activeObject), "Đóng");
    }
}
