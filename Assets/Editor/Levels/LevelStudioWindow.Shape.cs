using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public sealed partial class LevelStudioWindow
    {
        private Vector2 settingsScroll;
        private static readonly int[] ShapeSides = { 16, 24, 32 };
        private static readonly string[] ShapeSizes = { "16 × 16", "24 × 24", "32 × 32" };
        private static readonly Color InactiveCell = new(.23f, .26f, .30f);
        private static readonly Color MissingCell = new(1f, .84f, .46f);

        private void DrawShapeSettings()
        {
            var shape = (ShapePreset)EditorGUILayout.EnumPopup("Shape Preset", settings.Shape);
            if (shape != settings.Shape) settings.SetShape(shape);
            if (shape != ShapePreset.Rectangle)
                settings.Width = settings.Height = EditorGUILayout.IntPopup("Kích thước hình", settings.Width, ShapeSizes, ShapeSides);
            using (new EditorGUI.DisabledScope(shape != ShapePreset.Rectangle))
                settings.FullShape = EditorGUILayout.Toggle("Full Shape Mode", settings.Full);
            var size = new Vector2Int(settings.Width, settings.Height);
            if (size.x < 1 || size.y < 1 || size.x > LevelGenerationSettings.MaxWidth || size.y > LevelGenerationSettings.MaxHeight) return;
            using var row = new EditorGUILayout.HorizontalScope();
            var preview = GUILayoutUtility.GetRect(64, 64, GUILayout.Width(64));
            if (Event.current.type == EventType.Repaint)
            {
                float cell = 64f / Mathf.Max(size.x, size.y);
                EditorGUI.DrawRect(preview, InactiveCell);
                if (shape == ShapePreset.Rectangle)
                    EditorGUI.DrawRect(new Rect(preview.x, preview.y, cell * size.x, cell * size.y), GenerateColor);
                else
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++)
                            if (shape.Active(new Vector2Int(x * 2, y * 2), 16))
                                EditorGUI.DrawRect(new Rect(preview.x + x * 8, preview.y + (7 - y) * 8, 8, 8), GenerateColor);
            }
            using var text = new EditorGUILayout.VerticalScope();
            GUILayout.Label($"Active Cells: {shape.Cells(size)}", EditorStyles.boldLabel);
            GUILayout.Label(settings.Full ? "Yêu cầu 100% · 0 ô trống" : "Mật độ theo mẫu độ khó");
            GUILayout.Label(settings.Full ? "Chỉ nhận đúng tier và số mũi tên." : "Bật Full để lấp kín lưới.", EditorStyles.miniLabel);
        }

        private void DrawManualShape()
        {
            var shape = (ShapePreset)EditorGUILayout.EnumPopup("Shape Preset", level.editorShape);
            var size = level.gridDimensions;
            if (shape != ShapePreset.Rectangle)
            {
                int side = EditorGUILayout.IntPopup("Kích thước hình",
                    LevelShape.Supported(size.x, size.y) ? size.x : 16, ShapeSizes, ShapeSides);
                size = new Vector2Int(side, side);
            }
            if (shape != level.editorShape || size != level.gridDimensions) ChangeShape(shape, size);
            if (level.editorShape == ShapePreset.Rectangle)
            {
                bool full = EditorGUILayout.Toggle("Full Shape Mode", level.editorFullShape);
                if (full != level.editorFullShape)
                {
                    Edit("Đổi chế độ lấp đầy");
                    level.editorFullShape = full;
                }
            }
            if (level.UsesShape()) ShapeStatus(level);
        }

        private void ChangeShape(ShapePreset shape, Vector2Int size)
        {
            bool Outside(ArrowDefinition a) => a.occupiedPositions.Exists(p => !shape.Active(p, size.x));
            int count = level.arrows.Count(Outside);
            if (count > 0 && !EditorUtility.DisplayDialog("Đổi hình?",
                $"Có {count} mũi tên nằm ngoài {shape}. Đổi hình sẽ xóa các mũi tên này.", "Đổi và xóa", "Hủy")) return;
            Edit("Đổi hình");
            level.arrows.RemoveAll(Outside);
            level.editorShape = shape;
            level.editorFullShape = shape != ShapePreset.Rectangle;
            level.gridDimensions = size;
            ResetEditState();
            boardScroll = Vector2.zero;
            zoom = 1;
        }

        private void ShapeStatus(LevelData data)
        {
            var shape = data.editorShape;
            int total = shape.Cells(data.gridDimensions);
            var occupied = new HashSet<Vector2Int>(data.arrows.SelectMany(a => a.occupiedPositions));
            int inside = occupied.Count(p => Inside(p, data.gridDimensions) && shape.Active(p, data.gridDimensions.x));
            var a = AnalysisOf(data);
            bool completeShape = inside == total && occupied.Count == total && a.OccupiedCellCount == total &&
                a.IsGeometryValid && a.IsSolvable && (shape == ShapePreset.Rectangle || LevelShape.Supported(data.gridDimensions.x, data.gridDimensions.y));
            EditorGUILayout.LabelField($"{shape} · Active Cells {total} · Trống {total - inside}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Shape Coverage {inside / (double)total:P1}  ·  " +
                (completeShape ? "Hoàn chỉnh" : "Shape Incomplete"));
        }

        private static void PaintMask(Rect rect, LevelData data, float cell)
        {
            var occupied = new HashSet<Vector2Int>(data.arrows.SelectMany(a => a.occupiedPositions));
            for (int y = 0; y < data.gridDimensions.y; y++)
                for (int x = 0; x < data.gridDimensions.x; x++)
                {
                    var p = new Vector2Int(x, y);
                    bool active = data.editorShape.Active(p, data.gridDimensions.x);
                    if (active && occupied.Contains(p)) continue;
                    EditorGUI.DrawRect(new Rect(rect.x + x * cell, rect.yMax - (y + 1) * cell, cell, cell),
                        active ? MissingCell : InactiveCell);
                }
        }
    }
}
