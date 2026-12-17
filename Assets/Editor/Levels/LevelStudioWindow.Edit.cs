using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Manual editor. Changes go straight into the asset in memory, with Undo, and reach the disk only on Save.
    public sealed partial class LevelStudioWindow
    {
        private static readonly Color SelectedColor = new(1f, .78f, .10f), ErrorColor = new(.95f, .15f, .15f), DraftColor = new(.9f, .36f, .08f);

        [SerializeField] private LevelData level;
        [SerializeField] private bool showReport;
        private readonly List<Vector2Int> draft = new();
        private const string DrawKey = "ArrowMaze.LevelStudio.HeadFirst";
        private static readonly string[] DrawModes = { "Đuôi → Đầu", "Đầu → Đuôi" };
        private bool headFirst;

        // Keep pointer order for backtracking. Preview and commit share the same conversion.
        private List<Vector2Int> DraftPath()
        {
            var path = new List<Vector2Int>(draft);
            if (!headFirst) path.Reverse();
            return path;
        }
        [System.NonSerialized] private LevelData shownLevel;
        private Vector2 boardScroll, editScroll;
        [System.NonSerialized] private GUIStyle tagStyle, guideStyle, rulerStyle, rowRulerStyle;
        private static readonly Color RulerLine = new(.52f, .60f, .70f);

        private void Open(LevelData data)
        {
            if (data != level)
            {
                if (!ConfirmLeave()) return;
                SelectLevel(data);
            }
            SwitchTab(Tab.Edit);
        }

        // False when the user wants to stay on the current level.
        private bool ConfirmLeave()
        {
            if (!level || !EditorUtility.IsDirty(level)) return true;
            int choice = EditorUtility.DisplayDialogComplex("Level chưa lưu",
                $"\"{level.id}\" có thay đổi chưa lưu.\n\nNếu chuyển mà không lưu, thay đổi vẫn còn trong Unity nhưng sẽ mất khi đóng Unity.",
                "Lưu rồi chuyển", "Hủy", "Chuyển, chưa lưu");
            if (choice == 0) AssetDatabase.SaveAssetIfDirty(level);
            return choice != 1;
        }

        private void SelectLevel(LevelData next)
        {
            level = next;
            zoom = 1;
            boardScroll = Vector2.zero;
            GUIUtility.keyboardControl = 0;
            ResetEditState();
        }

        private void ResetEditState()
        {
            ResetSimulation();
            draft.Clear();
            SelectOnly(-1);
            showReport = false;
        }

        private void CreateLevel()
        {
            if (!ConfirmLeave()) return;
            var path = EditorUtility.SaveFilePanelInProject("Tạo level mới", "Level_Moi", "asset", "Chọn tên file mới cho level.", LevelDuplicates.PoolFolder);
            if (string.IsNullOrEmpty(path)) return;
            if (File.Exists(path))
            {
                ShowNotification(new GUIContent("File đã tồn tại. Hãy chọn tên khác."));
                return;
            }
            var data = CreateInstance<LevelData>();
            data.id = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(data, path);
            SelectLevel(data);
        }

        private void OpenFile()
        {
            var path = EditorUtility.OpenFilePanel("Mở level", LevelDuplicates.PoolFolder, "asset");
            if (string.IsNullOrEmpty(path)) return;
            var data = AssetDatabase.LoadAssetAtPath<LevelData>(FileUtil.GetProjectRelativePath(path));
            if (data) Open(data);
            else ShowNotification(new GUIContent("File này không phải LevelData trong project."));
        }

        private void Edit(string action)
        {
            Undo.RecordObject(level, action);
            ResetSimulation();
            EditorUtility.SetDirty(level);
            showReport = false;
        }

        private void EraseArrow(int index)
        {
            Edit("Xóa mũi tên");
            level.arrows.RemoveAt(index);
            SelectOnly(-1);
        }

        private void DrawEditTab()
        {
            if (level && selection.Exists(i => i < 0 || i >= level.arrows.Count)) SelectOnly(-1);
            DrawEditToolbar();
            if (!level)
            {
                GUI.Label(GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)),
                    "Chưa mở level nào.\n\nBấm \"Mới\" để vẽ từ đầu, \"Mở\" để chọn file,\nhoặc chọn một level ở tab Tự sinh level hay Kho level.", emptyStyle);
                return;
            }
            using var row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(SideWidth))) DrawEditSide();
            DrawCanvas(GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true)));
        }

        private void DrawEditToolbar()
        {
            static bool Button(string label, string tooltip) =>
                GUILayout.Button(new GUIContent(label, tooltip), EditorStyles.toolbarButton, GUILayout.MinWidth(54));
            using var bar = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            if (Button("Mới", "Tạo một file level trống")) { CreateLevel(); GUIUtility.ExitGUI(); }
            if (Button("Mở", "Chọn một file level có sẵn")) { OpenFile(); GUIUtility.ExitGUI(); }
            using var disabled = new EditorGUI.DisabledScope(!level);
            bool dirty = level && EditorUtility.IsDirty(level);
            using (new EditorGUI.DisabledScope(!dirty))
            {
                var old = GUI.backgroundColor;
                if (dirty) GUI.backgroundColor = SaveColor;
                if (Button(dirty ? "Lưu *" : "Lưu", "Ghi level đang sửa xuống file. Không lưu scene hay file khác."))
                {
                    AssetDatabase.SaveAssetIfDirty(level);
                    showReport = true;
                }
                GUI.backgroundColor = old;
            }
            GUILayout.Space(16);
            if (Button("Hoàn tác", "Ctrl+Z. Hoàn tác thao tác gần nhất trong Unity.")) { Undo.PerformUndo(); GUIUtility.ExitGUI(); }
            if (Button("Làm lại", "Ctrl+Y")) { Undo.PerformRedo(); GUIUtility.ExitGUI(); }
            using var previewLock = new EditorGUI.DisabledScope(simulation != null);
            GUILayout.Space(16);
            var nextTool = (EditTool)GUILayout.Toolbar((int)tool, ToolNames, EditorStyles.toolbarButton, GUILayout.Width(354));
            if (tool != nextTool)
            {
                tool = nextTool;
                moving = false;
                draft.Clear();
                if (tool != EditTool.Move && selection.Count > 1) SelectOnly(-1);
            }
            GUILayout.Space(16);
            using (new EditorGUI.DisabledScope(!level || selectedArrow < 0 || selectedArrow >= level.arrows.Count))
            {
                if (Button("Đảo chiều mũi tên", "Đổi đầu thành đuôi cho mũi tên đang chọn"))
                {
                    Edit("Đảo chiều mũi tên");
                    level.arrows[selectedArrow].occupiedPositions.Reverse();
                }
            }
            using (new EditorGUI.DisabledScope(selection.Count == 0))
                if (Button("Xóa đã chọn", "Xóa các mũi tên đang chọn")) DeleteSelection();
            using (new EditorGUI.DisabledScope(!level || level.arrows.Count == 0))
                if (Button("Xóa tất cả", "Xóa toàn bộ mũi tên trên lưới") &&
                    EditorUtility.DisplayDialog("Xóa tất cả?", $"Xóa {level.arrows.Count} mũi tên khỏi level này?", "Xóa", "Hủy"))
                {
                    Edit("Xóa tất cả mũi tên");
                    level.arrows.Clear();
                    SelectOnly(-1);
                }
            GUILayout.FlexibleSpace();
        }

        private void DrawEditSide()
        {
            guideStyle ??= new GUIStyle(EditorStyles.helpBox) { fontSize = 12, padding = new RectOffset(8, 8, 6, 6) };
            editScroll = EditorGUILayout.BeginScrollView(editScroll);
            var next = (LevelData)EditorGUILayout.ObjectField(new GUIContent("File level", "Có thể kéo một LevelData từ cửa sổ Project vào đây"), level, typeof(LevelData), false);
            if (next && next != level)
            {
                Open(next);
                GUIUtility.ExitGUI();
            }
            using (new EditorGUI.DisabledScope(simulation != null || moving || draft.Count > 0))
            {
                DrawManualShape();
                DrawIdAndGrid();
                DrawBoardTools();
            }
            using (new EditorGUI.DisabledScope(tool != EditTool.Draw || draft.Count > 0 || simulation != null))
            {
                bool mode = GUILayout.Toolbar(headFirst ? 1 : 0, DrawModes, GUILayout.Height(24)) == 1;
                if (headFirst != mode) EditorPrefs.SetBool(DrawKey, headFirst = mode);
            }
            GUILayout.Label(tool switch
            {
                EditTool.Move => "Shift + bấm để chọn nhiều. Kéo để di chuyển.\nChọn màu để tô nhóm. Delete để xóa nhóm.\nBấm ô trống để bỏ chọn. Esc để hủy kéo.",
                EditTool.Erase => "Bấm mũi tên để xóa. Ctrl+Z để hoàn tác.",
                _ => "Kéo để vẽ, kéo lùi để bỏ ô. Chuột phải để xóa.\nChọn màu cho nét mới. Ctrl + cuộn để zoom.\nCtrl+Z để hoàn tác. Ctrl+Y để làm lại."
            }, guideStyle);
            EditorGUILayout.LabelField(DescribePointer(), EditorStyles.wordWrappedLabel, GUILayout.Height(34));
            if (ColorButton("Kiểm tra và giải", "Tìm lỗi, thử giải và chấm độ khó bản đang sửa", GenerateColor)) showReport = true;
            DrawTestButton(level);
            EditorGUILayout.Space();
            if (showReport) DrawReport();
            else EditorGUILayout.LabelField("Bấm \"Kiểm tra và giải\" sau khi sửa để xem kết quả mới.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndScrollView();
        }

        private void DrawIdAndGrid()
        {
            var id = EditorGUILayout.DelayedTextField(new GUIContent("Tên (ID)", "Mỗi level trong campaign cần một ID riêng"), level.id);
            var old = level.gridDimensions;
            using var fixedShape = new EditorGUI.DisabledScope(level.editorShape != ShapePreset.Rectangle);
            int width = EditorGUILayout.DelayedIntField(new GUIContent("Chiều rộng lưới", $"Từ 1 đến {LevelGenerationSettings.MaxWidth}"), old.x);
            int height = EditorGUILayout.DelayedIntField(new GUIContent("Chiều cao lưới", $"Từ 1 đến {LevelGenerationSettings.MaxHeight}"), old.y);
            // Unity commits half-typed text right after focus is lost. Ignore it when another level has been opened meanwhile.
            if (Event.current.type == EventType.Repaint) shownLevel = level;
            if (shownLevel != level) return;
            // Clamp only what the user typed, so opening a bigger level does not change it.
            var size = new Vector2Int(width == old.x ? width : Mathf.Clamp(width, 1, LevelGenerationSettings.MaxWidth),
                height == old.y ? height : Mathf.Clamp(height, 1, LevelGenerationSettings.MaxHeight));
            if (size != old && level.arrows.Exists(a => a.occupiedPositions.Exists(p => p.x >= size.x || p.y >= size.y)))
            {
                ShowNotification(new GUIContent("Hãy xóa các mũi tên nằm ngoài lưới mới trước."));
                size = old;
            }
            if (size == old && id == level.id) return;
            Edit("Sửa thông tin level");
            level.id = id;
            level.gridDimensions = size;
            draft.Clear();
        }

        private string DescribePointer()
        {
            if (simulation != null) return "Đang mô phỏng. Bấm Đặt lại để tiếp tục vẽ.";
            if (moving && !CanMove(dragDelta)) return "Vị trí bị trùng hoặc ngoài lưới. Thả để hủy.";
            if (tool == EditTool.Move) return $"Đã chọn {selection.Count} mũi tên.";
            if (draft.Count == 1) return $"Đang vẽ: đây là {(headFirst ? "ĐẦU" : "ĐUÔI")}. Kéo sang ô bên cạnh để tạo thân.";
            if (draft.Count > 1) return $"Đang vẽ: {draft.Count} ô, mũi tên sẽ bay {DirectionOf(DraftPath())}. Thả chuột để hoàn thành.";
            if (selectedArrow < 0 || selectedArrow >= level.arrows.Count)
                return tool == EditTool.Erase ? "Chế độ xóa: bấm vào mũi tên cần xóa." : "Chế độ vẽ: kéo trên các ô trống.";
            var path = level.arrows[selectedArrow].occupiedPositions;
            return path.Count < 2 ? $"Đang chọn mũi tên {selectedArrow + 1}: chưa đủ 2 ô."
                : $"Đang chọn mũi tên {selectedArrow + 1}: {path.Count} ô, bay {DirectionOf(path)}.";
        }

        private static string DirectionOf(List<Vector2Int> path)
        {
            var step = path[0] - path[1];
            return step.x > 0 ? "sang phải →" : step.x < 0 ? "sang trái ←" : step.y > 0 ? "lên trên ↑" : "xuống dưới ↓";
        }

        private void DrawReport()
        {
            var a = AnalysisOf(level);
            if (string.IsNullOrWhiteSpace(level.id)) EditorGUILayout.HelpBox("Level chưa có tên (ID).", MessageType.Error);
            if (a.IsSolvable)
                EditorGUILayout.HelpBox($"Level hợp lệ và giải được.\nĐộ khó: {TierName(a)}, {a.DifficultyScore:F2} điểm.", MessageType.Info);
            else
            {
                EditorGUILayout.HelpBox((a.IsGeometryValid ? "Level không giải được." : "Level có lỗi, cần sửa trước khi chơi.")
                    + (a.ErrorArrows.Count > 0 ? "\nMũi tên có lỗi được tô đỏ trên lưới." : ""), MessageType.Error);
                foreach (var error in a.ValidationErrors.Take(12)) EditorGUILayout.LabelField("• " + error, EditorStyles.wordWrappedLabel);
                if (a.ValidationErrors.Count > 12) EditorGUILayout.LabelField($"... và {a.ValidationErrors.Count - 12} lỗi khác.");
            }
            if (!a.IsGeometryValid) return;
            Row("Số mũi tên", a.ArrowCount);
            DrawMetrics(a);
            DrawSolution(a);
        }

        private void DrawCanvas(Rect area)
        {
            var size = level.gridDimensions;
            const float margin = 14, ruler = 24;
            var e = Event.current;
            if (e.type == EventType.ScrollWheel && e.control && area.Contains(e.mousePosition) && !moving && draft.Count == 0)
            {
                zoom = Mathf.Clamp(zoom - e.delta.y * .05f, .2f, 5f);
                e.Use();
                Repaint();
            }
            // Keep a strip on the top and left so the rulers stay in view when scrolled and never cover a cell.
            var view = new Rect(area.x + ruler, area.y + ruler, area.width - ruler, area.height - ruler);
            float cell = Mathf.Max(1, zoom * Mathf.Min(100, (view.width - 2 * margin) / size.x, (view.height - 2 * margin) / size.y));
            var content = new Rect(0, 0, Mathf.Max(cell * size.x + 2 * margin, view.width - 16), Mathf.Max(cell * size.y + 2 * margin, view.height - 16));
            boardScroll = GUI.BeginScrollView(view, boardScroll, content);
            var board = new Rect(0, 0, cell * size.x, cell * size.y) { center = content.center };
            if (simulation != null && simulation == AnalysisOf(level))
            {
                if (Event.current.type == EventType.Repaint) DrawBoard(board, level, cell, true, true);
            }
            else
            {
                if (Event.current.type == EventType.Repaint) DrawEditBoard(board, cell);
                HandlePointer(board, cell, Event.current);
            }
            GUI.EndScrollView();
            if (Event.current.type == EventType.Repaint) DrawRulers(area, view, view.position + board.position - boardScroll, size, cell);
        }

        // Numbers every 5 cells, counted from 1 at the top left, plus the last column and row. Repaint only.
        // origin is the board's top left corner in window space. The numbers hug the board and stop at the view's edge when scrolled.
        private void DrawRulers(Rect area, Rect view, Vector2 origin, Vector2Int size, float cell)
        {
            if (rulerStyle == null)
            {
                var text = EditorGUIUtility.isProSkin ? new Color(.86f, .90f, .96f) : new Color(.20f, .25f, .32f);
                rulerStyle = new GUIStyle(EditorStyles.miniBoldLabel) { fontSize = 11, padding = new RectOffset(), alignment = TextAnchor.LowerCenter, normal = { textColor = text } };
                rowRulerStyle = new GUIStyle(rulerStyle) { alignment = TextAnchor.MiddleRight };
            }
            float top = Mathf.Max(view.y, origin.y) - area.y, left = Mathf.Max(view.x, origin.x) - area.x;
            GUI.BeginClip(new Rect(view.x, area.y, view.width, area.height));
            foreach (int n in RulerMarks(size.x, cell, 16))
                GUI.Label(new Rect(origin.x - view.x + (n - .5f) * cell - 15, top - 17, 30, 15), n.ToString(), rulerStyle);
            GUI.EndClip();
            GUI.BeginClip(new Rect(area.x, view.y, area.width, view.height));
            foreach (int n in RulerMarks(size.y, cell, 12))
                GUI.Label(new Rect(left - 25, origin.y - view.y + (n - .5f) * cell - 7, 22, 14), n.ToString(), rowRulerStyle);
            GUI.EndClip();
        }

        // 5, 10, 15... and the last cell. A multiple of 5 too close to the last label gives way to it.
        private static IEnumerable<int> RulerMarks(int count, float cell, float labelSize)
        {
            for (int n = 5; n < count; n += 5)
                if ((count - n) * cell >= labelSize) yield return n;
            if (count > 0) yield return count;
        }

        private void DrawEditBoard(Rect board, float cell)
        {
            DrawBoard(board, level, cell, marks: true);
            bool hasSelection = selectedArrow >= 0 && selectedArrow < level.arrows.Count;
            foreach (int i in selection) Highlight(i, SelectedColor);
            if (showReport) // Red wins over the selection. The head and tail tags still mark the selected arrow.
                foreach (var i in AnalysisOf(level).ErrorArrows) Highlight(i, ErrorColor);
            for (int i = 0; i < level.arrows.Count; i++)
            {
                var path = level.arrows[i].occupiedPositions;
                if (path.Count == 0 || i == selectedArrow) continue;
                DrawDisc(CellCenter(board, cell, path[^1]), cell * .07f, Color.white);
                if (cell >= 18) DrawTag(CellCenter(board, cell, path[0]), (i + 1).ToString(), new Color(.15f, .18f, .25f, .75f));
            }
            if (moving && dragDelta != Vector2Int.zero)
            {
                var color = CanMove(dragDelta) ? SelectedColor : ErrorColor;
                foreach (int i in selection)
                    DrawPath(board, level.arrows[i].occupiedPositions.ConvertAll(p => p + dragDelta), color, cell);
            }
            else if (hasSelection) DrawEnds(level.arrows[selectedArrow].occupiedPositions);
            if (draft.Count > 0)
            {
                var path = DraftPath();
                DrawPath(board, path, brush >= 0 && palette && brush < palette.arrowColors.Length ? palette.arrowColors[brush] : DraftColor, cell);
                if (path.Count == 1 && !headFirst)
                    DrawTag(CellCenter(board, cell, path[0]), "ĐUÔI", new Color(.25f, .30f, .40f));
                else DrawEnds(path);
            }

            void Highlight(int i, Color color)
            {
                var path = level.arrows[i].occupiedPositions;
                if (path.Count == 0) return;
                DrawDisc(CellCenter(board, cell, path[0]), cell * .42f, color);
                DrawLine(board, path, color, cell, 16);
                DrawPath(board, path, ColorOf(level, i), cell);
            }

            // Head, tail, and the dotted route the arrow will fly.
            void DrawEnds(List<Vector2Int> path)
            {
                if (path.Count == 0) return;
                var head = CellCenter(board, cell, path[0]);
                if (path.Count > 1)
                {
                    var step = path[0] - path[1];
                    var edge = new Vector3(step.x > 0 ? board.xMax : step.x < 0 ? board.x : head.x, step.y > 0 ? board.y : step.y < 0 ? board.yMax : head.y);
                    var old = Handles.color;
                    Handles.color = DraftColor;
                    Handles.DrawDottedLine(head, edge, 4);
                    Handles.color = old;
                    DrawTag(CellCenter(board, cell, path[^1]), "ĐUÔI", new Color(.25f, .30f, .40f));
                }
                DrawTag(head, "ĐẦU", DraftColor);
            }
        }

        private void DrawTag(Vector3 center, string text, Color background)
        {
            tagStyle ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            var size = tagStyle.CalcSize(new GUIContent(text));
            var rect = new Rect(0, 0, size.x + 2, 14) { center = center };
            EditorGUI.DrawRect(rect, background);
            GUI.Label(rect, text, tagStyle);
        }

        // Repaint only.
        private void DrawBoard(Rect rect, LevelData data, float cell, bool simulate = false, bool marks = false)
        {
            var size = data.gridDimensions;
            EditorGUI.DrawRect(rect, new Color(0.94f, 0.96f, 0.99f));
            if (data.UsesShape()) PaintMask(rect, data, cell);
            var old = Handles.color;
            Handles.color = new Color(0.75f, 0.81f, 0.88f);
            for (int x = 1; x < size.x; x++)
                Handles.DrawLine(new Vector2(rect.x + x*cell, rect.y), new Vector2(rect.x + x*cell, rect.yMax));
            for (int y = 1; y < size.y; y++)
                Handles.DrawLine(new Vector2(rect.x, rect.y + y*cell), new Vector2(rect.xMax, rect.y + y*cell));
            if (marks) // Darker line after every 5 cells, matching the rulers.
            {
                Handles.color = RulerLine;
                for (int x = 5; x < size.x; x += 5)
                    Handles.DrawLine(new Vector2(rect.x + x*cell, rect.y), new Vector2(rect.x + x*cell, rect.yMax));
                for (int y = 5; y < size.y; y += 5)
                    Handles.DrawLine(new Vector2(rect.x, rect.y + y*cell), new Vector2(rect.xMax, rect.y + y*cell));
            }
            Handles.color = old;
            for (int i = 0; i < data.arrows.Count; i++)
            {
                if (simulate && removed.Contains(i)) continue;
                var path = data.arrows[i].occupiedPositions;
                DrawPath(rect, path, ColorOf(data, i), cell);
                if (simulate && path.Count > 0 && cell >= 18)
                    DrawTag(CellCenter(rect, cell, path[0]), (i + 1).ToString(), new Color(.15f, .18f, .25f, .75f));
            }
        }

        private static Vector3 CellCenter(Rect rect, float cell, Vector2Int p) => new(rect.x + (p.x + .5f)*cell, rect.yMax - (p.y + .5f)*cell, 0);

        private static void DrawDisc(Vector3 center, float radius, Color color)
        {
            var old = Handles.color;
            Handles.color = color;
            Handles.DrawSolidDisc(center, Vector3.forward, radius);
            Handles.color = old;
        }

        // Width is in pixels for a 36 pixel cell.
        private static void DrawLine(Rect rect, List<Vector2Int> path, Color color, float cell, float width)
        {
            if (path.Count < 2) return;
            var old = Handles.color;
            Handles.color = color;
            Handles.DrawAAPolyLine(EditorGUIUtility.whiteTexture, width * cell / 36, path.ConvertAll(p => CellCenter(rect, cell, p)).ToArray());
            Handles.color = old;
        }

        private static void DrawPath(Rect rect, List<Vector2Int> path, Color color, float cell)
        {
            if (path.Count == 0) return;
            float scale = cell / 36;
            var head = CellCenter(rect, cell, path[0]);
            DrawDisc(head, 4 * scale, color);
            if (path.Count < 2) return;
            DrawLine(rect, path, color, cell, 6);
            var old = Handles.color;
            Handles.color = color;
            var forward = (head - CellCenter(rect, cell, path[1])).normalized;
            var side = Vector3.Cross(forward, Vector3.forward) * 9 * scale;
            Handles.DrawAAConvexPolygon(head + forward * 13 * scale, head - forward * 5 * scale + side, head - forward * 5 * scale - side);
            Handles.color = old;
        }

        private void HandlePointer(Rect rect, float cell, Event e)
        {
            if (e.type == EventType.KeyDown && !EditorGUIUtility.editingTextField)
            {
                if (e.keyCode == KeyCode.Escape) { moving = false; draft.Clear(); }
                else if (tool == EditTool.Move && selection.Count > 0 && (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace))
                    DeleteSelection();
                else return;
                e.Use();
                Repaint();
                return;
            }
            var p = new Vector2Int(Mathf.FloorToInt((e.mousePosition.x - rect.x) / cell),
                level.gridDimensions.y - 1 - Mathf.FloorToInt((e.mousePosition.y - rect.y) / cell));
            if (moving && (e.type == EventType.MouseDrag || e.rawType == EventType.MouseUp))
            {
                HandleMove(p, e);
                return;
            }
            if (e.rawType == EventType.MouseUp && draft.Count > 0)
            {
                if (draft.Count >= 2)
                {
                    Edit("Vẽ mũi tên");
                    var arrow = new ArrowDefinition { occupiedPositions = DraftPath() };
                    if (brush >= 0 && palette && brush < palette.arrowColors.Length) arrow.arrowColor = palette.arrowColors[brush];
                    level.arrows.Add(arrow);
                    SelectOnly(level.arrows.Count - 1);
                }
                draft.Clear();
                Repaint();
                return;
            }
            if (!rect.Contains(e.mousePosition)) return;
            if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag) return;
            if (e.type == EventType.MouseDown)
            {
                GUIUtility.keyboardControl = 0; // So that Ctrl+Z undoes the board, not a text field.
                draft.Clear();
                int owner = level.arrows.FindIndex(a => a.occupiedPositions.Contains(p));
                if (owner >= 0 && (e.button == 1 || e.button == 0 && tool == EditTool.Erase)) EraseArrow(owner);
                else if (e.button == 0 && tool == EditTool.Move) BeginMove(owner, p, e.shift);
                else if (e.button == 0)
                {
                    SelectOnly(owner);
                    if (owner < 0 && tool == EditTool.Draw && level.editorShape.Active(p, level.gridDimensions.x)) draft.Add(p);
                }
            }
            else if (draft.Count > 0 && e.button == 0)
            {
                int visited = draft.IndexOf(p);
                if (visited >= 0) draft.RemoveRange(visited + 1, draft.Count - visited - 1);
                var step = p - draft[^1];
                if (step.x != 0 && step.y != 0) return;
                var delta = new Vector2Int(System.Math.Sign(step.x), System.Math.Sign(step.y));
                while (draft[^1] != p)
                {
                    var next = draft[^1] + delta;
                    if (!level.editorShape.Active(next, level.gridDimensions.x) || draft.Contains(next) || level.arrows.Exists(a => a.occupiedPositions.Contains(next))) break;
                    draft.Add(next);
                }
            }
            e.Use();
            Repaint();
        }
    }
}
