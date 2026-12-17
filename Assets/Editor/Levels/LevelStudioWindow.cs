using System;
using System.Collections.Generic;
using System.Linq;
using ArrowMaze.Gameplay;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // One window, four tabs. This file holds what the tabs share: analysis cache, preview, details, play test.
    public sealed partial class LevelStudioWindow : EditorWindow
    {
        private enum Tab { Generate, Edit, Pool, Campaign }

        private const float SideWidth = 340, DetailWidth = 310;
        private static readonly Vector2 FullMinSize = new(1000, 600), CompactSize = new(360, 90);
        private static readonly Color GenerateColor = new(.45f, .70f, 1f), TestColor = new(.50f, .90f, .55f), SaveColor = new(1f, .80f, .40f);
        private static readonly GUIContent[] TabNames =
        {
            new("1. Tự sinh level", "Chọn độ khó và để công cụ tự tạo level"),
            new("2. Chỉnh sửa thủ công", "Vẽ, sửa, kiểm tra và lưu một level"),
            new("3. Kho level", "Các level trong Assets/Levels và các thư mục con"),
            new("4. Campaign", "Thứ tự level trong game, chỉ xem"),
        };
        // In DifficultyTier order.
        private static readonly string[] TierNames = { "Dễ (Easy)", "Thường (Normal)", "Khó (Hard)", "Siêu khó (Super Hard)" };
        private static readonly string[] TierFilterNames = TierNames.Prepend("Tất cả").ToArray();

        [SerializeField] private Tab tab;
        [SerializeField] private bool showDetails, isCompact, compactForTest;
        [SerializeField] private Rect fullPosition;
        private ArrowPaletteSO palette;
        // NonSerialized, or Unity turns null into an empty object on a domain reload.
        [NonSerialized] private GUIStyle rowStyle, emptyStyle;
        private readonly Dictionary<LevelData, (int version, LevelAnalysisResult result)> analyses = new();
        [NonSerialized] private LevelAnalysisResult simulation;
        private readonly HashSet<int> removed = new();
        private bool autoSolve;
        private double nextStep;
        private Vector2 detailScroll, windowScroll;

        [MenuItem("Tools/Arrow Maze/Level Studio", priority = 0)]
        public static void ShowWindow() => GetWindow<LevelStudioWindow>("Level Studio");

        private void OnEnable()
        {
            minSize = isCompact ? CompactSize : FullMinSize;
            headFirst = EditorPrefs.GetBool(DrawKey, false);
            ResetSimulation();
            palette = AssetDatabase.LoadAssetAtPath<ArrowPaletteSO>("Assets/Art/Gameplay/ArrowPalette.asset");
            EnableGenerate();
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        // Not OnDisable, which also runs before every domain reload.
        private void OnDestroy() => ClearLevels();

        private void OnUndoRedo()
        {
            analyses.Clear();
            ResetEditState();
            Repaint();
        }

        private void OnProjectChange()
        {
            ResetSimulation();
            analyses.Clear();
            pool = null;
            Repaint();
        }

        private void OnGUI()
        {
            rowStyle ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, richText = true, fixedHeight = 40, clipping = TextClipping.Clip, padding = new RectOffset(8, 4, 2, 2) };
            emptyStyle ??= new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, wordWrap = true };
            if (Event.current.type == EventType.Layout) TrackUnsavedChanges();
            if (isCompact)
            {
                DrawCompact();
                return;
            }

            // Docked panes can be smaller than EditorWindow.minSize.
            if (position.width < FullMinSize.x || position.height < FullMinSize.y)
            {
                using var scroll = new EditorGUILayout.ScrollViewScope(windowScroll);
                windowScroll = scroll.scrollPosition;
                using var content = new EditorGUILayout.VerticalScope(GUILayout.MinWidth(FullMinSize.x), GUILayout.MinHeight(FullMinSize.y));
                DrawStudio();
            }
            else DrawStudio();
        }

        private void DrawStudio()
        {
            Tab next;
            using (new EditorGUILayout.HorizontalScope())
            {
                next = (Tab)GUILayout.Toolbar((int)tab, TabNames, GUILayout.Height(30));
                if (!docked && GUILayout.Button("Thu gọn", GUILayout.Width(85), GUILayout.Height(30)))
                {
                    GUIUtility.keyboardControl = 0;
                    Shrink(false);
                    GUIUtility.ExitGUI();
                }
            }
            if (next != tab)
            {
                SwitchTab(next);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.Space(4);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("Unity đang ở Play Mode. Thoát Play Mode để chơi thử level khác.", MessageType.Info);
            switch (tab)
            {
                case Tab.Generate: DrawGenerateTab(); break;
                case Tab.Edit: DrawEditTab(); break;
                case Tab.Pool: DrawPoolTab(); break;
                case Tab.Campaign: DrawCampaignTab(); break;
            }
        }

        // A floating window always covers the Game view, so it shrinks to a corner during a play test.
        private void Shrink(bool forTest)
        {
            var main = EditorGUIUtility.GetMainWindowPosition();
            fullPosition = position;
            compactForTest = forTest;
            isCompact = true;
            minSize = CompactSize;
            position = new Rect(main.xMax - CompactSize.x - 20, main.y + 60, CompactSize.x, CompactSize.y);
        }

        // Only test mode restores automatically when Play Mode ends.
        private void Update()
        {
            if (isCompact && (docked || compactForTest && !EditorApplication.isPlayingOrWillChangePlaymode)) Restore();
            if (autoSolve && !isCompact && EditorApplication.timeSinceStartup >= nextStep) Step();
        }

        private void Restore()
        {
            isCompact = false;
            minSize = FullMinSize;
            if (!docked) position = fullPosition;
            Repaint();
        }

        private void DrawCompact()
        {
            if (!compactForTest)
            {
                EditorGUILayout.LabelField(TabNames[(int)tab].text, EditorStyles.boldLabel);
                if (GUILayout.Button("Khôi phục Level Studio", GUILayout.Height(30)))
                {
                    Restore();
                    GUIUtility.ExitGUI();
                }
                return;
            }
            EditorGUILayout.LabelField("Đang chơi thử trong cửa sổ Game.", EditorStyles.boldLabel);
            if (ColorButton("■ Dừng và quay lại Level Studio", "Thoát Play Mode", TestColor)) EditorApplication.ExitPlaymode();
        }

        private void SwitchTab(Tab next)
        {
            ResetSimulation();
            tab = next;
            GUIUtility.keyboardControl = 0;
            Repaint();
        }

        // Unity asks before closing the window while hasUnsavedChanges is set.
        private void TrackUnsavedChanges()
        {
            int unsaved = levels.Count(l => !l.Exported);
            bool edited = level && EditorUtility.IsDirty(level);
            hasUnsavedChanges = edited || unsaved > 0;
            saveChangesMessage = (edited ? $"Level đang sửa \"{level.id}\" chưa được lưu.\n" : "")
                + (unsaved > 0 ? $"{unsaved} level vừa sinh chưa được lưu vào Pool và sẽ mất khi đóng cửa sổ.\n" : "")
                + "\nSave: lưu tất cả các level nói trên.\nDiscard: đóng mà không lưu.\nCancel: quay lại.";
        }

        public override void SaveChanges()
        {
            if (level) AssetDatabase.SaveAssetIfDirty(level);
            foreach (var l in levels) if (!l.Exported) SaveToPool(l);
            base.SaveChanges();
        }

        // Analyzes again only after the level changes, never because of a repaint.
        private LevelAnalysisResult AnalysisOf(LevelData data)
        {
            int version = EditorUtility.GetDirtyCount(data);
            if (!analyses.TryGetValue(data, out var entry) || entry.version != version)
                analyses[data] = entry = (version, LevelAnalyzer.Analyze(data));
            return entry.result;
        }

        private static string TierName(LevelAnalysisResult a) => a.DifficultyTier is { } tier ? TierNames[(int)tier] : "chưa xếp loại";
        private static string StatusOf(LevelAnalysisResult a) => !a.IsGeometryValid ? "Có lỗi" : a.IsSolvable ? "Giải được" : "Không giải được";

        private string RowText(LevelData data, string prefix = "", string suffix = "")
        {
            var a = AnalysisOf(data);
            var size = data.gridDimensions;
            if (AssetDatabase.Contains(data) && EditorUtility.IsDirty(data)) suffix += "  <b>*</b>";
            return $"{prefix}<b>{data.id}</b>{suffix}\n<size=11>{size.x}x{size.y} | {data.arrows.Count} mũi tên | {TierName(a).Split(" (")[0]} | {(a.DifficultyScore is { } s ? $"{s:F1} điểm" : "không có điểm")} | {StatusOf(a)}</size>";
        }

        private static bool ColorButton(string label, string tooltip, Color color, float height = 28)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            bool clicked = GUILayout.Button(new GUIContent(label, tooltip), GUILayout.Height(height));
            GUI.backgroundColor = old;
            return clicked;
        }

        // Shared by Generate, Pool and Campaign. Callers pass the level picked before this event, so the layout stays stable.
        private void DrawBrowser(Action list, LevelData data, string emptyText, Action actions)
        {
            using var row = new EditorGUILayout.HorizontalScope();
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(SideWidth))) list();
            var area = GUILayoutUtility.GetRect(0, 0, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            if (data) DrawPreview(area, data);
            else GUI.Label(area, emptyText, emptyStyle);
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(DetailWidth)))
                if (data)
                {
                    using var scroll = new EditorGUILayout.ScrollViewScope(detailScroll);
                    detailScroll = scroll.scrollPosition;
                    DrawDetails(data);
                    EditorGUILayout.Space();
                    actions();
                    DrawSolution(AnalysisOf(data));
                }
        }

        private void DrawPreview(Rect area, LevelData data)
        {
            if (Event.current.type != EventType.Repaint) return;
            var size = data.gridDimensions;
            if (size.x < 1 || size.y < 1) return;
            float cell = Mathf.Min((area.width - 20) / size.x, (area.height - 20) / size.y);
            var board = new Rect(0, 0, cell * size.x, cell * size.y) { center = area.center };
            DrawBoard(board, data, cell, simulation == AnalysisOf(data));
        }

        private Color ColorOf(LevelData data, int i) => palette && palette.arrowColors.Length > 0
            ? palette.Resolve(i, data.arrows[i].arrowColor) : data.arrows[i].arrowColor;

        private static void Row(string name, object value, string tooltip = "") =>
            EditorGUILayout.LabelField(new GUIContent(name, tooltip), new GUIContent(value.ToString()));

        private void DrawDetails(LevelData data)
        {
            var a = AnalysisOf(data);
            EditorGUILayout.LabelField("Level đang chọn", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(data.id, EditorStyles.wordWrappedLabel, GUILayout.Height(32));
            Row("Kích thước lưới", $"{data.gridDimensions.x} x {data.gridDimensions.y}");
            Row("Số mũi tên", data.arrows.Count);
            Row("Độ khó", TierName(a));
            Row("Điểm độ khó", a.DifficultyScore is { } score ? $"{score:F2} / 100" : "-", "Điểm càng cao level càng khó");
            Row("Trạng thái", StatusOf(a));
            if (data.UsesShape()) ShapeStatus(data);
            showDetails = EditorGUILayout.Foldout(showDetails, "Chi tiết phân tích", true);
            if (!showDetails) return;
            foreach (var error in a.ValidationErrors.Take(8)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (a.IsGeometryValid) DrawMetrics(a);
            if (tab == Tab.Generate) DrawDiversity(data, a);
        }

        private static void DrawMetrics(LevelAnalysisResult a)
        {
            Row("Đi được ngay", $"{a.InitialFreeCount} ({a.InitialFreeCount / (double)a.ArrowCount:P0})", "Số mũi tên thoát được ngay khi bắt đầu (Initial Free)");
            Row("Số lớp phụ thuộc", a.IsSolvable ? a.DependencyDepth : "-", "Số lượt gỡ, mỗi lượt gỡ hết các mũi tên đang thoát được (Dependency Depth)");
            Row("Áp lực lựa chọn", a.IsSolvable ? $"{a.WavePressure:F3}" : "-", "Càng gần 1 thì mỗi lượt càng ít nước đi đúng (Wave Pressure)");
            Row("Số khúc cua TB", $"{a.MeanBends:F2}", "Số lần đổi hướng trung bình của một mũi tên (Mean Bends)");
            Row("Mật độ lưới", $"{a.BoardDensity:P1}", "Tỷ lệ ô có mũi tên (Board Density)");
            Row("Độ kín", $"{a.Compactness:P1}", "Tỷ lệ cạnh của ô có mũi tên giáp mũi tên khác hoặc biên, không tính vùng trống ngoài hình (Compactness)");
        }

        // The preview keeps its own set of removed indices. Original paths, indices and colors stay intact.
        private void ResetSimulation()
        {
            simulation = null;
            removed.Clear();
            autoSolve = false;
        }

        private void Step()
        {
            var order = simulation.SolutionOrder;
            if (removed.Count < order.Count) removed.Add(order[removed.Count]);
            if (removed.Count == order.Count) autoSolve = false;
            nextStep = EditorApplication.timeSinceStartup + .65;
            Repaint();
        }

        private void DrawSolution(LevelAnalysisResult a)
        {
            if (simulation != null && simulation != a) ResetSimulation();
            if (!a.IsSolvable) return;
            var order = a.SolutionOrder;
            int step = removed.Count;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Mô phỏng lời giải   ·   Bước {step}/{order.Count}", EditorStyles.boldLabel);
            Row("Số nước tối thiểu", a.MinimumSuccessfulMoves);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(step == order.Count))
                {
                    if (GUILayout.Button("Từng bước"))
                    {
                        simulation = a;
                        autoSolve = false;
                        Step();
                    }
                    if (GUILayout.Button(autoSolve ? "Tạm dừng" : "Tự động"))
                    {
                        simulation = a;
                        autoSolve = !autoSolve;
                        if (autoSolve) Step();
                    }
                }
                if (GUILayout.Button("Đặt lại")) ResetSimulation();
            }
            EditorGUILayout.LabelField(step == order.Count ? "Đã giải xong" : $"Tiếp theo: mũi tên {order[step] + 1}");
            EditorGUILayout.LabelField("Thứ tự giải: " + string.Join(", ", order.Select(i => i + 1)), EditorStyles.wordWrappedLabel);
        }

        private void DrawTestButton(LevelData data)
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (ColorButton("▶ Chơi thử", "Chơi toàn bộ level, kể cả khi chưa lưu. Không ảnh hưởng tiến độ chơi.", TestColor))
                {
                    PlayTest(data);
                    GUIUtility.ExitGUI();
                }
        }

        private void PlayTest(LevelData data)
        {
            var a = AnalysisOf(data);
            if (!a.IsGeometryValid)
            {
                EditorUtility.DisplayDialog("Chưa chơi thử được", "Hãy sửa các lỗi sau trước:\n\n" + string.Join("\n", a.ValidationErrors.Take(8)), "Đóng");
                return;
            }
            if (!a.IsSolvable && !EditorUtility.DisplayDialog("Level không giải được",
                    string.Join("\n", a.ValidationErrors) + "\n\nBạn vẫn muốn chơi thử?", "Vẫn chơi thử", "Hủy")) return;
            if (LevelPlaytest.Start(data) is { } error) ShowNotification(new GUIContent(error));
            else if (!docked) Shrink(true);
        }
    }
}
