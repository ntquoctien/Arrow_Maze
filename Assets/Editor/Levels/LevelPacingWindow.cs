using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public sealed class LevelPacingWindow : EditorWindow
    {
        [SerializeField] private DefaultAsset poolFolder;
        [SerializeField] private LevelConfigSO config;
        [SerializeField, Min(1)] private int cycles = 1;
        [SerializeField, Range(1, 30)] private int maxSideGrowth = 5;
        private readonly List<Entry> preview = new();
        private string message = "Chọn thư mục Pool và LevelConfig.";
        private Vector2 scroll;

        private sealed class Entry
        {
            public LevelData level;
            public int waves, side, count;
            public float pressure, tangle, score;
            public bool tall;
        }

        [MenuItem("Tools/Arrow Maze/Sắp xếp độ khó (Level Pacing)")]
        public static void Open() => GetWindow<LevelPacingWindow>("Sắp xếp độ khó");

        private void OnGUI()
        {
            poolFolder = (DefaultAsset)EditorGUILayout.ObjectField("Thư mục Pool", poolFolder, typeof(DefaultAsset), false);
            config = (LevelConfigSO)EditorGUILayout.ObjectField("LevelConfig", config, typeof(LevelConfigSO), false);
            cycles = Mathf.Max(1, EditorGUILayout.IntField("Số chu kỳ (5 level)", cycles));
            maxSideGrowth = Mathf.Max(1, EditorGUILayout.IntField("Mức tăng cạnh tối đa", maxSideGrowth));
            if (GUILayout.Button("Phân tích độ khó và xem trước thứ tự")) Analyze();
            using (new EditorGUI.DisabledScope(preview.Count != cycles * 5 || !config))
                if (GUILayout.Button("Ghi vào LevelConfig") && EditorUtility.DisplayDialog("Ghi đè LevelConfig?",
                    $"Danh sách {config.LevelCount} mục hiện tại sẽ được thay bằng {preview.Count} level trong bản xem trước.", "Ghi đè", "Hủy")) Apply();
            if (GUILayout.Button("Kiểm tra LevelConfig")) message = LevelValidator.CheckConfig(config);
            EditorGUILayout.HelpBox(message, MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var e in preview) EditorGUILayout.LabelField(e.level.id, $"{e.score:F1} điểm | {e.waves} lớp | {e.count} mũi tên | cạnh dài {e.side}");
            EditorGUILayout.EndScrollView();
        }

        private void Analyze()
        {
            preview.Clear();
            var path = AssetDatabase.GetAssetPath(poolFolder);
            if (!AssetDatabase.IsValidFolder(path)) { message = "Hãy chọn thư mục Pool."; return; }
            var pool = AssetDatabase.FindAssets("t:LevelData", new[] { path })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<LevelData>)
                .Where(x => x && LevelValidator.Validate(x, out _) == null).Select(Measure).ToList();
            if (pool.Count < cycles * 5) { message = "Không đủ level hợp lệ và giải được."; return; }
            ScoreAll(pool);
            var unused = pool.OrderBy(e => e.score).ThenBy(e => e.level.id, StringComparer.Ordinal).ToList();
            // The first level must be readable on a phone and have at least one opening.
            var first = unused.FirstOrDefault(e => e.side <= 6 && e.count <= 5);
            if (first == null) { message = "Không có level phù hợp làm màn đầu (cạnh tối đa 6 ô, tối đa 5 mũi tên)."; return; }
            preview.Add(first); unused.Remove(first);
            for (int rank = 1; rank < cycles * 5; rank++)
            {
                int role = rank % 5, cycle = rank / 5;
                float previous = preview[preview.Count - 1].score;
                float floor = role == 0 ? preview[(cycle - 1) * 5].score : previous;
                var candidates = unused.Where(e => e.score > floor && e.side <= preview[preview.Count-1].side + maxSideGrowth).ToList();
                if (candidates.Count == 0) { preview.Clear(); message = "Không xếp được thứ tự tăng dần với Pool và giới hạn kích thước hiện tại."; return; }
                // A rest starts just above the previous cycle baseline; other roles climb toward the pool maximum.
                float target = role == 0 ? floor : Mathf.Lerp(floor, unused[unused.Count - 1].score, 1f / (5 - role));
                var chosen = candidates.OrderBy(e => Mathf.Abs(e.score - target) +
                    (preview.Count >= 2 && e.tall == preview[preview.Count-1].tall && e.tall == preview[preview.Count-2].tall ? 2f : 0f))
                    .ThenBy(e => e.level.id, StringComparer.Ordinal).First();
                preview.Add(chosen); unused.Remove(chosen);
            }
            message = "Đây mới là bản xem trước. Hãy kiểm tra trước khi ghi vào LevelConfig.";
        }

        private static Entry Measure(LevelData data)
        {
            var result = LevelAnalyzer.Analyze(data);
            int w = data.gridDimensions.x, h = data.gridDimensions.y;
            return new Entry { level = data, waves = result.DependencyDepth, side = Mathf.Max(w, h), count = result.ArrowCount,
                pressure = (float)result.WavePressure, tangle = (float)result.MeanBends, tall = h > w };
        }

        private static void ScoreAll(List<Entry> pool)
        {
            float Percentile(Func<Entry,float> get, Entry e)
            {
                float value=get(e);
                return pool.Count == 0 ? 0 : (float)pool.Count(x=>get(x)<value)/pool.Count;
            }
            foreach(var e in pool)
                e.score=100f*(.30f*Percentile(x=>x.waves,e)+.25f*Percentile(x=>x.pressure,e)
                    +.20f*Percentile(x=>x.count,e)+.15f*Percentile(x=>x.side,e)+.10f*Percentile(x=>x.tangle,e));
        }

        private void Apply()
        {
            if (preview.Count != cycles*5 || !config) return;
            var ids = new HashSet<string>();
            foreach(var e in preview)
                if (!e.level || !ids.Add(e.level.id) || LevelValidator.Validate(e.level, out _) != null)
                { message = "Bản xem trước có level lỗi hoặc bị lặp."; return; }
            Undo.RecordObject(config, "Ghi LevelConfig");
            config.levels = preview.Select((e,i)=>new LevelConfig { levelDefinition=e.level, type=(LevelType)(i%5) }).ToList();
            EditorUtility.SetDirty(config); AssetDatabase.SaveAssetIfDirty(config);
            message = LevelValidator.CheckConfig(config);
        }
    }
}
