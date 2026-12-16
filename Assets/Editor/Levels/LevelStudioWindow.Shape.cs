using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public sealed partial class LevelStudioWindow
    {
        private Vector2 settingsScroll;
        private static readonly Color InactiveCell = new(.23f, .26f, .30f);
        private static readonly Color MissingCell = new(1f, .84f, .46f);

        private void DrawShapeSettings()
        {
            var shape = (ShapePreset)EditorGUILayout.EnumPopup("Shape Preset", settings.Shape);
            if (shape != settings.Shape) settings.SetShape(shape);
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
                for (int y = 0; y < size.y; y++)
                    for (int x = 0; x < size.x; x++)
                        if (shape.Active(new Vector2Int(x, y)))
                            EditorGUI.DrawRect(new Rect(preview.x + x * cell, preview.y + (size.y - y - 1) * cell, cell, cell), GenerateColor);
            }
            using var text = new EditorGUILayout.VerticalScope();
            GUILayout.Label($"Active Cells: {shape.Cells(size)}", EditorStyles.boldLabel);
            GUILayout.Label(settings.Full ? "Yêu cầu 100% · 0 ô trống" : "Mật độ theo mẫu độ khó");
            GUILayout.Label(settings.Full ? "Chỉ nhận đúng tier và số mũi tên." : "Bật Full để lấp kín lưới.", EditorStyles.miniLabel);
        }

        private void DrawManualShape()
        {
            var shape = (ShapePreset)EditorGUILayout.EnumPopup("Shape Preset", level.editorShape);
            if (shape != level.editorShape) ChangeShape(shape);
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

        private void ChangeShape(ShapePreset shape)
        {
            bool Outside(ArrowDefinition a) => a.occupiedPositions.Exists(p => !shape.Active(p));
            int count = level.arrows.Count(Outside);
            if (count > 0 && !EditorUtility.DisplayDialog("Đổi hình?",
                $"Có {count} mũi tên nằm ngoài {shape}. Đổi hình sẽ xóa các mũi tên này.", "Đổi và xóa", "Hủy")) return;
            Edit("Đổi hình");
            level.arrows.RemoveAll(Outside);
            level.editorShape = shape;
            level.editorFullShape = shape != ShapePreset.Rectangle;
            if (level.editorFullShape) level.gridDimensions = new Vector2Int(16, 16);
            ResetEditState();
            boardScroll = Vector2.zero;
            zoom = 1;
        }

        private void ShapeStatus(LevelData data)
        {
            var shape = data.editorShape;
            int total = shape.Cells(data.gridDimensions);
            var occupied = new HashSet<Vector2Int>(data.arrows.SelectMany(a => a.occupiedPositions));
            int inside = occupied.Count(p => Inside(p, data.gridDimensions) && shape.Active(p));
            var a = AnalysisOf(data);
            bool completeShape = inside == total && occupied.Count == total && a.OccupiedCellCount == total &&
                a.IsGeometryValid && a.IsSolvable && (shape == ShapePreset.Rectangle || data.gridDimensions == new Vector2Int(16, 16));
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
                    bool active = data.editorShape.Active(p);
                    if (active && occupied.Contains(p)) continue;
                    EditorGUI.DrawRect(new Rect(rect.x + x * cell, rect.yMax - (y + 1) * cell, cell, cell),
                        active ? MissingCell : InactiveCell);
                }
        }
    }
}
