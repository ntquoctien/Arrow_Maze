using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public sealed partial class LevelStudioWindow
    {
        private enum EditTool { Draw, Move, Erase }
        private static readonly string[] ToolNames = { "Vẽ", "Chọn / Di chuyển", "Xóa" };
        [SerializeField] private EditTool tool;
        [SerializeField] private List<int> selection = new();
        [SerializeField] private float zoom = 1;
        [SerializeField] private int brush = -1;
        [System.NonSerialized] private bool moving;
        private Vector2Int dragOrigin, dragDelta;
        private int selectedArrow => selection.Count == 1 ? selection[0] : -1;

        private void SelectOnly(int index)
        {
            moving = false;
            selection.Clear();
            if (index >= 0) selection.Add(index);
        }

        private void DeleteSelection()
        {
            if (selection.Count == 0) return;
            Edit("Xóa mũi tên đã chọn");
            foreach (int i in selection.OrderByDescending(i => i)) level.arrows.RemoveAt(i);
            SelectOnly(-1);
        }

        private void DrawBoardTools()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Edge("Trái", Vector2Int.left);
                Edge("Phải", Vector2Int.right);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                Edge("Trên", Vector2Int.up);
                Edge("Dưới", Vector2Int.down);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label($"Zoom {zoom:P0}", GUILayout.Width(80));
                zoom = GUILayout.HorizontalSlider(zoom, .2f, 5f);
                if (GUILayout.Button("Vừa lưới", GUILayout.Width(75)))
                {
                    zoom = 1;
                    boardScroll = Vector2.zero;
                }
            }
            if (!palette || palette.arrowColors.Length == 0) return;
            if (brush >= palette.arrowColors.Length) brush = -1;
            using var disabled = new EditorGUI.DisabledScope(tool == EditTool.Erase);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Tự động", "Dùng màu theo thứ tự mũi tên"), GUILayout.Width(72), GUILayout.Height(24)))
                    SetBrush(-1);
                for (int i = 0; i < palette.arrowColors.Length; i++)
                {
                    var rect = GUILayoutUtility.GetRect(18, 24, GUILayout.ExpandWidth(true));
                    if (GUI.Button(rect, new GUIContent("", $"Màu {i + 1}"))) SetBrush(i);
                    if (Event.current.type != EventType.Repaint) continue;
                    if (brush == i) EditorGUI.DrawRect(rect, Color.white);
                    EditorGUI.DrawRect(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 4), palette.arrowColors[i]);
                }
            }
        }

        private void SetBrush(int index)
        {
            brush = index;
            if (tool != EditTool.Move || selection.Count == 0) return;
            Edit("Đổi màu mũi tên");
            var color = index < 0 ? new ArrowDefinition().arrowColor : palette.arrowColors[index];
            foreach (int i in selection) level.arrows[i].arrowColor = color;
        }

        private void Edge(string label, Vector2Int side)
        {
            using var fixedShape = new EditorGUI.DisabledScope(level.editorShape != ShapePreset.Rectangle);
            int length = side.x == 0 ? level.gridDimensions.y : level.gridDimensions.x;
            int limit = side.x == 0 ? LevelGenerationSettings.MaxHeight : LevelGenerationSettings.MaxWidth;
            GUILayout.Label(label, GUILayout.Width(54));
            using (new EditorGUI.DisabledScope(length <= 1))
                if (GUILayout.Button("−", GUILayout.Width(46))) ResizeEdge(side, -1);
            using (new EditorGUI.DisabledScope(length >= limit))
                if (GUILayout.Button("+", GUILayout.Width(46))) ResizeEdge(side, 1);
        }

        private static bool Inside(Vector2Int p, Vector2Int size) =>
            p.x >= 0 && p.y >= 0 && p.x < size.x && p.y < size.y;

        private void ResizeEdge(Vector2Int side, int amount)
        {
            var axis = new Vector2Int(Mathf.Abs(side.x), Mathf.Abs(side.y));
            var size = level.gridDimensions + axis * amount;
            var shift = side.x < 0 || side.y < 0 ? axis * amount : Vector2Int.zero;
            if (level.arrows.Exists(a => a.occupiedPositions.Exists(p => !Inside(p + shift, size))))
            {
                ShowNotification(new GUIContent("Cạnh này còn mũi tên. Hãy di chuyển hoặc xóa trước."));
                return;
            }
            Edit("Điều chỉnh cạnh lưới");
            level.gridDimensions = size;
            foreach (var arrow in level.arrows) Translate(arrow, shift);
            boardScroll = Vector2.zero;
        }

        private static void Translate(ArrowDefinition arrow, Vector2Int delta)
        {
            var path = arrow.occupiedPositions;
            for (int i = 0; i < path.Count; i++) path[i] += delta;
        }

        private bool CanMove(Vector2Int delta)
        {
            var occupied = new HashSet<Vector2Int>();
            for (int i = 0; i < level.arrows.Count; i++)
                if (!selection.Contains(i)) occupied.UnionWith(level.arrows[i].occupiedPositions);
            foreach (int i in selection)
                foreach (var p in level.arrows[i].occupiedPositions)
                    if (!Inside(p + delta, level.gridDimensions) || !level.editorShape.Active(p + delta, level.gridDimensions.x) || !occupied.Add(p + delta)) return false;
            return true;
        }

        private void BeginMove(int owner, Vector2Int cell, bool toggle)
        {
            if (toggle)
            {
                if (owner >= 0 && !selection.Remove(owner)) selection.Add(owner);
                return;
            }
            if (!selection.Contains(owner)) SelectOnly(owner);
            moving = owner >= 0;
            dragOrigin = cell;
            dragDelta = Vector2Int.zero;
        }

        private void HandleMove(Vector2Int cell, Event e)
        {
            dragDelta = cell - dragOrigin;
            if (e.rawType == EventType.MouseUp)
            {
                moving = false;
                if (dragDelta != Vector2Int.zero && CanMove(dragDelta))
                {
                    Edit("Di chuyển mũi tên");
                    foreach (int i in selection) Translate(level.arrows[i], dragDelta);
                }
            }
            e.Use();
            Repaint();
        }
    }
}
