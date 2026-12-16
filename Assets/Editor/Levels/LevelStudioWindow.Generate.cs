using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Generated levels stay in memory until saved to the pool. They survive domain reloads and Play Mode, and go away with the window.
    public sealed partial class LevelStudioWindow
    {
        [SerializeField] private int preset;
        [SerializeField] private LevelGenerationSettings settings;
        [SerializeField] private List<GeneratedLevel> levels = new();
        [SerializeField] private int selected;
        [SerializeField] private string summary;
        [SerializeField] private bool complete, showAdvanced;
        private LevelGenerationProfile[] presets;
        private Vector2 generatedScroll;
        [System.NonSerialized] private LevelAnalysisResult diversitySource;
        [System.NonSerialized] private LevelDiversity diversity;
        private string batchSimilarity;

        private void EnableGenerate()
        {
            presets = LevelGenerationProfile.CreatePresets();
            // After a domain reload Unity restores the fields, so keep them.
            if (settings == null || string.IsNullOrEmpty(settings.Profile?.Name)) UsePreset(0);
            settings.BindMask();
            levels.RemoveAll(l => !l.Data);
        }

        private void ClearLevels()
        {
            diversitySource = null;
            foreach (var l in levels) DestroyImmediate(l.Data);
            levels.Clear();
            analyses.Clear();
            summary = null;
            selected = 0;
        }

        private void UsePreset(int index)
        {
            var shape = settings?.Shape ?? ShapePreset.Rectangle;
            bool full = settings?.Full ?? false;
            bool diverse = settings?.VisualDiversity ?? false;
            preset = index;
            settings = new LevelGenerationSettings(presets[index])
                { LevelCount = settings?.LevelCount > 0 ? settings.LevelCount : 5, Seed = settings?.LevelCount > 0 ? settings.Seed : 1 };
            settings.SetShape(shape);
            settings.FullShape = full;
            settings.VisualDiversity = diverse;
        }

        // The saved asset takes over once it exists, so later edits show up here and in the play test.
        private static LevelData Current(GeneratedLevel l) => l.Exported ? l.Exported : l.Data;

        private void DrawGenerateTab()
        {
            var picked = selected < levels.Count ? levels[selected] : null;
            DrawBrowser(() =>
            {
                float available = Mathf.Max(position.height, FullMinSize.y) - 210;
                using (var scroll = new EditorGUILayout.ScrollViewScope(settingsScroll, GUILayout.MaxHeight(Mathf.Min(available, showAdvanced ? 535 : 430))))
                {
                    settingsScroll = scroll.scrollPosition;
                    DrawSettings();
                }
                DrawGeneratedList();
            }, picked == null ? null : Current(picked),
                "Chưa có level nào.\n\n1. Chọn độ khó ở cột bên trái.\n2. Bấm \"Sinh level\".\n3. Bấm vào một level trong danh sách để xem ở đây.",
                () => DrawGeneratedActions(picked));
        }

        private void DrawSettings()
        {
            EditorGUILayout.LabelField("Thiết lập sinh level", EditorStyles.boldLabel);
            int tier = EditorGUILayout.Popup(new GUIContent("Độ khó", "Đổi độ khó sẽ nạp lại kích thước lưới và số mũi tên phù hợp"),
                (int)settings.Tier, TierNames.Select(n => new GUIContent(n)).ToArray());
            if (tier != (int)settings.Tier) UsePreset(tier);
            int next = EditorGUILayout.Popup(new GUIContent("Mẫu có sẵn", "Bộ thông số đã cân chỉnh. Mẫu thử nghiệm là lưới lớn, chưa dùng cho campaign."),
                preset, presets.Select(p => new GUIContent(p.Name)).ToArray());
            if (next != preset) UsePreset(next);
            DrawShapeSettings();
            settings.VisualDiversity = EditorGUILayout.Toggle(new GUIContent("Visual Diversity Mode",
                "Đa dạng nét vẽ và giảm mẫu lặp. Có thể thử thêm một ứng viên trong ngân sách."), settings.VisualDiversity);
            if (settings.Tier == DifficultyTier.Hard || settings.Tier == DifficultyTier.SuperHard)
            {
                settings.ChallengeMode = EditorGUILayout.Toggle("Challenge Mode", settings.ChallengeMode);
                if (settings.ChallengeActive)
                    EditorGUILayout.HelpBox(settings.Tier == DifficultyTier.Hard
                        ? "Mục tiêu mềm: 7–9 lớp, 15–25% đi ngay."
                        : "Mục tiêu mềm: 10–12 lớp, 10–20% đi ngay.", MessageType.None);
            }
            using (new EditorGUI.DisabledScope(settings.Shape != ShapePreset.Rectangle))
            {
                settings.Width = EditorGUILayout.IntField(new GUIContent("Chiều rộng lưới",
                    $"Số cột, từ {LevelGenerationSettings.MinSide} đến {LevelGenerationSettings.MaxWidth}"), settings.Width);
                settings.Height = EditorGUILayout.IntField(new GUIContent("Chiều cao lưới",
                    $"Số hàng, từ {LevelGenerationSettings.MinSide} đến {LevelGenerationSettings.MaxHeight}"), settings.Height);
            }
            settings.ArrowCount = EditorGUILayout.IntField(new GUIContent("Số mũi tên",
                $"Số mũi tên trong mỗi level, tối đa {LevelGenerationSettings.MaxArrows}"), settings.ArrowCount);
            settings.LevelCount = EditorGUILayout.IntField(new GUIContent("Số level cần sinh", "Số level muốn có trong lần sinh này"), settings.LevelCount);
            using (new EditorGUILayout.HorizontalScope())
            {
                settings.Seed = EditorGUILayout.IntField(new GUIContent("Seed", "Số khởi tạo ngẫu nhiên. Cùng seed và cùng thiết lập cho ra cùng các level."), settings.Seed);
                if (GUILayout.Button(new GUIContent("Đổi seed", "Chọn seed ngẫu nhiên để có bộ level khác"), GUILayout.Width(70)))
                {
                    GUIUtility.keyboardControl = 0;
                    settings.Seed = Random.Range(1, 1000000);
                }
            }
            EditorGUILayout.LabelField("Mới dùng thì giữ nguyên mẫu có sẵn. Đổi seed để có bộ level khác.", EditorStyles.wordWrappedMiniLabel);

            showAdvanced = EditorGUILayout.Foldout(showAdvanced, "Thiết lập nâng cao", true);
            if (showAdvanced)
            {
                settings.MaxAttempts = EditorGUILayout.IntField(new GUIContent("Số lần thử tối đa", "0 là tự động: 10 lần cho mỗi level"), settings.MaxAttempts);
                settings.TimeLimitSeconds = EditorGUILayout.DoubleField(new GUIContent("Giới hạn giây", "Dừng sinh khi hết thời gian này"), settings.TimeLimitSeconds);
                settings.MaxArrowLength = EditorGUILayout.IntField(new GUIContent("Độ dài tối đa",
                    $"Số ô tối đa của một mũi tên, từ {LevelGenerationSettings.MinLength} đến {LevelGenerationSettings.MaxLength}"), settings.MaxArrowLength);
                settings.CandidatesPerArrow = EditorGUILayout.IntField(new GUIContent("Số phương án thử", "Số đường đi thử cho mỗi mũi tên. Nhiều hơn thì chậm hơn."), settings.CandidatesPerArrow);
            }

            var error = settings.Validate();
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            using (new EditorGUI.DisabledScope(error != null))
                if (ColorButton("Sinh level", "Tạo level mới trong bộ nhớ, chưa lưu thành file", GenerateColor, 34))
                {
                    int unsaved = levels.Count(l => !l.Exported);
                    if (unsaved == 0 || EditorUtility.DisplayDialog("Sinh level mới?",
                            $"{unsaved} level trong danh sách chưa lưu vào Pool và sẽ bị bỏ.", "Bỏ và sinh mới", "Hủy")) Run();
                    GUIUtility.ExitGUI(); // The progress bar breaks the current layout pass.
                }
        }

        private void Run()
        {
            ClearLevels();
            try
            {
                var r = LevelBatchGenerator.Generate(settings, r => EditorUtility.DisplayCancelableProgressBar("Đang sinh level",
                    $"Đã có {r.AcceptedCount}/{r.RequestedCount} level, lần thử {r.AttemptCount + 1}/{settings.AttemptLimit}",
                    r.AcceptedCount / (float)r.RequestedCount));
                levels.AddRange(r.AcceptedLevels);
                complete = r.AcceptedCount == r.RequestedCount;
                summary = $"Đã sinh {r.AcceptedCount}/{r.RequestedCount} level sau {r.AttemptCount} lần thử ({r.ElapsedTime.TotalSeconds:F1} giây).";
                if (complete) return;
                summary += r.StopReason switch
                {
                    BatchStopReason.AttemptLimit => " Đã hết số lần thử.",
                    BatchStopReason.TimeLimit => " Đã hết thời gian.",
                    BatchStopReason.Cancelled => " Bạn đã hủy.",
                    _ => "",
                };
                if (settings.Full) summary += $"\nSai mask hoặc thiếu ô: {r.CoverageMismatchCount}. Tốt nhất: {r.BestOccupied}/{settings.CountAllowedCells()} ô.";
                summary += $"\nBị loại: thiếu mũi tên {r.IncompleteCount}, sai hình học {r.InvalidGeometryCount}, không giải được {r.UnsolvableCount},"
                    + $" lệch mật độ {r.DensityMismatchCount}, lệch độ khó {r.DifficultyMismatchCount}, trùng {r.DuplicateCount}."
                    + "\nThử đổi seed, hoặc chọn lại mẫu có sẵn.";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private void DrawGeneratedList()
        {
            if (string.IsNullOrEmpty(summary)) return;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Level vừa sinh", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(summary, complete ? MessageType.Info : MessageType.Warning);
            generatedScroll = EditorGUILayout.BeginScrollView(generatedScroll);
            selected = GUILayout.SelectionGrid(selected,
                levels.Select((l, i) => RowText(Current(l), $"{i + 1}. ", l.Exported ? "  (đã lưu)" : "")).ToArray(), 1, rowStyle, GUILayout.Width(SideWidth - 20));
            EditorGUILayout.EndScrollView();
            using (new EditorGUI.DisabledScope(levels.TrueForAll(l => l.Exported)))
                if (ColorButton("Lưu tất cả vào Pool", "Lưu mọi level chưa lưu trong danh sách", SaveColor, 24))
                    foreach (var l in levels)
                        if (!l.Exported) SaveToPool(l);
        }

        private void DrawDiversity(LevelData data, LevelAnalysisResult analysis)
        {
            if (selected < 0 || selected >= levels.Count || !analysis.IsGeometryValid) return;
            var picked = levels[selected];
            if (!settings.VisualDiversity && !picked.Diverse) return;
            if (diversitySource != analysis)
            {
                diversitySource = analysis;
                diversity = new LevelDiversity(data);
                var others = levels.Select(Current).Where(l => l && l != data && AnalysisOf(l).IsGeometryValid)
                    .Select(l => diversity.Similarity(new LevelDiversity(l))).ToList();
                batchSimilarity = others.Count == 0 ? "—" : others.Average().ToString("P1");
            }
            Row("Shape Diversity", $"{diversity.ShapeDiversity:P1}", "Trung bình tỷ lệ hình riêng ở các nhóm 2–3, 4–6, 7–10 và 11+ ô");
            Row("Length Diversity", $"{diversity.LengthDiversity:P1}", "Xác suất hai lượt chọn ngẫu nhiên có độ dài khác nhau");
            Row("Dominant Shape Ratio", $"{diversity.Dominant:P1}");
            Row("Repetitive Pattern Ratio", $"{diversity.Zigzag:P1}", "Tỷ lệ mũi tên có đoạn zigzag đều");
            Row("Parallel Ratio", $"{diversity.Parallel:P1}", "Tỷ lệ ô nằm trên hai nét chạy thẳng sát nhau từ bốn ô trở lên");
            Row("Batch Similarity", batchSimilarity, "Độ giống trung bình với các level còn lại trong đợt");
            Row("Fallback (chia dải)", $"{(picked.Repacked ? "Có" : "Không")} · {picked.Mutations} lần sửa");
        }

        private void DrawGeneratedActions(GeneratedLevel picked)
        {
            DrawTestButton(Current(picked));
            bool saved = picked.Exported;
            if (GUILayout.Button(new GUIContent(saved ? "Sửa level" : "Lưu vào Pool và sửa", "Mở level trong tab Chỉnh sửa thủ công"), GUILayout.Height(28)))
            {
                if (!saved) SaveToPool(picked);
                Open(picked.Exported);
                GUIUtility.ExitGUI();
            }
            using (new EditorGUI.DisabledScope(saved))
                if (ColorButton(saved ? "Đã lưu vào Pool" : "Lưu vào Pool", $"Tạo một file LevelData mới trong {LevelDuplicates.PoolFolder}. Không tự thêm vào campaign.", SaveColor))
                    SaveToPool(picked);
            Row("Seed", picked.Seed, "Seed riêng của level này");
        }

        // An independent asset. It is not added to LevelConfig.
        private static void SaveToPool(GeneratedLevel l)
        {
            var ids = AssetDatabase.FindAssets("t:LevelData").Select(AssetDatabase.GUIDToAssetPath)
                .Select(p => AssetDatabase.LoadAssetAtPath<LevelData>(p).id).ToHashSet();
            string PathOf(string name) => $"{LevelDuplicates.PoolFolder}/{name}.asset";
            string id = l.Data.id;
            for (int n = 2; ids.Contains(id) || AssetDatabase.AssetPathExists(PathOf(id)); n++) id = $"{l.Data.id}_{n}";

            var copy = Instantiate(l.Data);
            copy.hideFlags = HideFlags.None;
            copy.id = id;
            AssetDatabase.CreateAsset(copy, PathOf(id));
            l.Exported = copy;
        }
    }
}
