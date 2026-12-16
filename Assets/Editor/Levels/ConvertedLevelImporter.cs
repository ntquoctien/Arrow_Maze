using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public static class ConvertedLevelImporter
    {
        [MenuItem("Tools/Arrow Maze/Nhập level đã chuyển đổi")]
        private static void ImportDialog()
        {
            var source = EditorUtility.OpenFilePanel("Chọn level đã chuyển đổi", "", "asset");
            if (string.IsNullOrEmpty(source)) return;
            var destination = EditorUtility.SaveFilePanelInProject("Lưu level đã nhập", Path.GetFileNameWithoutExtension(source), "asset", "Chọn đường dẫn mới.");
            if (string.IsNullOrEmpty(destination)) return;
            try { Import(source, destination); }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Nhập level thất bại", e.Message, "Đóng"); }
        }

        public static LevelData Import(string source, string destination)
        {
            if (File.Exists(destination)) throw new InvalidOperationException("File đích đã tồn tại.");
            var content = File.ReadAllText(source);
            var dim = Regex.Match(content, @"gridDimensions:\s*\{x:\s*(\d+),\s*y:\s*(\d+)\}");
            if (!dim.Success) throw new FormatException("File thiếu gridDimensions.");
            var data = ScriptableObject.CreateInstance<LevelData>();
            try
            {
                data.id = Path.GetFileNameWithoutExtension(destination);
                data.gridDimensions = new Vector2Int(int.Parse(dim.Groups[1].Value), int.Parse(dim.Groups[2].Value));
                var blocks = Regex.Split(content, @"(?m)^\s*- occupiedPositions:\s*$");
                if (blocks.Length < 2) throw new FormatException("Không tìm thấy mũi tên nào.");
                for (int i = 1; i < blocks.Length; i++)
                {
                    var arrow = new ArrowDefinition();
                    foreach (Match cell in Regex.Matches(blocks[i], @"- \{x:\s*(-?\d+),\s*y:\s*(-?\d+)\}"))
                        arrow.occupiedPositions.Add(new Vector2Int(int.Parse(cell.Groups[1].Value), int.Parse(cell.Groups[2].Value)));
                    var c = Regex.Match(blocks[i], @"arrowColor:\s*\{r:\s*([^,]+),\s*g:\s*([^,]+),\s*b:\s*([^,]+),\s*a:\s*([^}]+)\}");
                    if (!c.Success) throw new FormatException("Thiếu màu mũi tên.");
                    float Parse(int n) => float.Parse(c.Groups[n].Value, CultureInfo.InvariantCulture);
                    arrow.arrowColor = new Color(Parse(1), Parse(2), Parse(3), Parse(4));
                    data.arrows.Add(arrow);
                }
                var error = LevelValidator.Validate(data, out var report);
                if (error != null) throw new FormatException(error);
                AssetDatabase.CreateAsset(data, destination);
                Debug.Log(report);
                return data;
            }
            catch { if (!AssetDatabase.Contains(data)) UnityEngine.Object.DestroyImmediate(data); throw; }
        }
    }
}
