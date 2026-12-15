using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public sealed class LevelEditorWindow : EditorWindow
    {
        private const int Cell = 36;
        [SerializeField] private LevelData level;
        private readonly List<Vector2Int> draft = new();
        private Vector2 scroll;
        private string message;

        [MenuItem("Tools/Arrow Maze/Level Editor")]
        public static void ShowWindow() => GetWindow<LevelEditorWindow>("Arrow Maze");

        private void OnEnable() => Undo.undoRedoPerformed += ResetPreview;
        private void OnDisable() => Undo.undoRedoPerformed -= ResetPreview;

        private void ResetPreview()
        {
            draft.Clear();
            message = null;
            Repaint();
        }

        private void SelectLevel(LevelData next)
        {
            level = next;
            draft.Clear();
            message = null;
            scroll = Vector2.zero;
        }

        private void CreateLevel()
        {
            var path = EditorUtility.SaveFilePanelInProject("New level", "Level", "asset", "Choose a new filename.");
            if (string.IsNullOrEmpty(path)) return;
            if (File.Exists(path))
            {
                ShowNotification(new GUIContent("Choose a new file."));
                return;
            }
            var data = CreateInstance<LevelData>();
            data.id = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(data, path);
            SelectLevel(data);
        }

        private void Edit(string action)
        {
            Undo.RecordObject(level, action);
            EditorUtility.SetDirty(level);
            message = null;
        }

        private void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var next = (LevelData)EditorGUILayout.ObjectField(level, typeof(LevelData), false);
                if (next != level) SelectLevel(next);
                if (GUILayout.Button("New", GUILayout.Width(55))) CreateLevel();
            }
            if (!level) return;
            var id = EditorGUILayout.DelayedTextField("Level ID", level.id);
            var size = EditorGUILayout.Vector2IntField("Grid", level.gridDimensions);
            size = Vector2Int.Max(Vector2Int.one, size);
            if (size != level.gridDimensions &&
                level.arrows.Exists(a => a.occupiedPositions.Exists(p => p.x >= size.x || p.y >= size.y)))
            {
                ShowNotification(new GUIContent("Erase arrows outside the new grid first."));
                size = level.gridDimensions;
            }
            if (size != level.gridDimensions || id != level.id)
            {
                Edit("Edit level");
                level.id = id;
                level.gridDimensions = size;
                draft.Clear();
            }
            EditorGUILayout.HelpBox("Drag from head to tail. Right-click to erase an arrow. Undo with Ctrl+Z.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Validate / Solve"))
                {
                    var error = LevelValidator.Validate(level, out var report);
                    message = error ?? report;
                }
                if (GUILayout.Button("Save"))
                {
                    AssetDatabase.SaveAssetIfDirty(level);
                    message = LevelValidator.Validate(level, out var report) ?? report;
                }
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.None);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            var rect = GUILayoutUtility.GetRect(Cell * (float)size.x, Cell * (float)size.y, GUILayout.ExpandWidth(false));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(0.94f, 0.96f, 0.99f));
                Handles.BeginGUI();
                var old = Handles.color;
                Handles.color = new Color(0.75f, 0.81f, 0.88f);
                for (int x = 1; x < size.x; x++)
                    Handles.DrawLine(new Vector2(rect.x + x*Cell, rect.y), new Vector2(rect.x + x*Cell, rect.yMax));
                for (int y = 1; y < size.y; y++)
                    Handles.DrawLine(new Vector2(rect.x, rect.y + y*Cell), new Vector2(rect.xMax, rect.y + y*Cell));
                foreach (var arrow in level.arrows) DrawPath(rect, arrow.occupiedPositions, arrow.arrowColor);
                DrawPath(rect, draft, new Color(0.9f, 0.36f, 0.08f));
                Handles.color = old;
                Handles.EndGUI();
            }
            HandlePointer(rect, Event.current);
            EditorGUILayout.EndScrollView();
        }

        private static void DrawPath(Rect rect, List<Vector2Int> path, Color color)
        {
            if (path.Count == 0) return;
            Vector3 Center(Vector2Int p) => new(rect.x + (p.x + .5f)*Cell, rect.yMax - (p.y + .5f)*Cell, 0);
            Handles.color = color;
            var head = Center(path[0]);
            Handles.DrawSolidDisc(head, Vector3.forward, 4);
            if (path.Count < 2) return;
            Handles.DrawAAPolyLine(6, path.ConvertAll(Center).ToArray());
            var forward = (head - Center(path[1])).normalized;
            var side = Vector3.Cross(forward, Vector3.forward) * 9;
            Handles.DrawAAConvexPolygon(head + forward * 13, head - forward * 5 + side, head - forward * 5 - side);
        }

        private void HandlePointer(Rect rect, Event e)
        {
            if (e.rawType == EventType.MouseUp && draft.Count > 0)
            {
                if (draft.Count >= 2)
                {
                    Edit("Draw arrow");
                    level.arrows.Add(new ArrowDefinition { occupiedPositions = new List<Vector2Int>(draft) });
                }
                draft.Clear();
                Repaint();
                return;
            }
            if (!rect.Contains(e.mousePosition)) return;
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag) return;
            var p = new Vector2Int((int)((e.mousePosition.x - rect.x) / Cell),
                level.gridDimensions.y - 1 - (int)((e.mousePosition.y - rect.y) / Cell));
            var owner = level.arrows.Find(a => a.occupiedPositions.Contains(p));
            if (e.type == EventType.MouseDown)
            {
                draft.Clear();
                if (e.button == 1 && owner != null)
                {
                    Edit("Erase arrow");
                    level.arrows.Remove(owner);
                }
                else if (e.button == 0 && owner == null) draft.Add(p);
            }
            else if (draft.Count > 0 && e.button == 0)
            {
                var step = p - draft[^1];
                if (step.x != 0 && step.y != 0) return;
                var delta = new Vector2Int(System.Math.Sign(step.x), System.Math.Sign(step.y));
                while (draft[^1] != p)
                {
                    var cell = draft[^1] + delta;
                    if (draft.Contains(cell) || level.arrows.Exists(a => a.occupiedPositions.Contains(cell))) break;
                    draft.Add(cell);
                }
            }
            e.Use();
            Repaint();
        }
    }
}
