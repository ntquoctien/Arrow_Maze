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
        private string message = "Select a pool folder and level config.";
        private Vector2 scroll;

        private sealed class Entry
        {
            public LevelData level;
            public int waves, side, count;
            public float pressure, tangle, score;
            public bool tall;
        }

        [MenuItem("Tools/Arrow Maze/Level Pacing")]
        public static void Open() => GetWindow<LevelPacingWindow>("Level Pacing");

        private void OnGUI()
        {
            poolFolder = (DefaultAsset)EditorGUILayout.ObjectField("Level pool", poolFolder, typeof(DefaultAsset), false);
            config = (LevelConfigSO)EditorGUILayout.ObjectField("Level config", config, typeof(LevelConfigSO), false);
            cycles = Mathf.Max(1, EditorGUILayout.IntField("Cycles (5 levels each)", cycles));
            maxSideGrowth = Mathf.Max(1, EditorGUILayout.IntField("Max side increase", maxSideGrowth));
            if (GUILayout.Button("Analyze Difficulty / Preview Level Order")) Analyze();
            using (new EditorGUI.DisabledScope(preview.Count != cycles * 5 || !config))
                if (GUILayout.Button("Generate Level Config")) Apply();
            if (GUILayout.Button("Validate Level Config")) message = LevelValidator.CheckConfig(config);
            EditorGUILayout.HelpBox(message, MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var e in preview) EditorGUILayout.LabelField(e.level.id, $"score {e.score:F1} | waves {e.waves} | {e.count} arrows | {e.side} max side");
            EditorGUILayout.EndScrollView();
        }

        private void Analyze()
        {
            preview.Clear();
            var path = AssetDatabase.GetAssetPath(poolFolder);
            if (!AssetDatabase.IsValidFolder(path)) { message = "Choose a level pool folder."; return; }
            var pool = AssetDatabase.FindAssets("t:LevelData", new[] { path })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<LevelData>)
                .Where(x => x && LevelValidator.Validate(x, out _) == null).Select(Measure).ToList();
            if (pool.Count < cycles * 5) { message = "Not enough valid, solvable levels."; return; }
            ScoreAll(pool);
            var unused = pool.OrderBy(e => e.score).ThenBy(e => e.level.id, StringComparer.Ordinal).ToList();
            // The first level must be readable on a phone and have at least one opening.
            var first = unused.FirstOrDefault(e => e.side <= 6 && e.count <= 5);
            if (first == null) { message = "No suitable tutorial level (max 6 cells per side and 5 arrows)."; return; }
            preview.Add(first); unused.Remove(first);
            for (int rank = 1; rank < cycles * 5; rank++)
            {
                int role = rank % 5, cycle = rank / 5;
                float previous = preview[preview.Count - 1].score;
                float floor = role == 0 ? preview[(cycle - 1) * 5].score : previous;
                var candidates = unused.Where(e => e.score > floor && e.side <= preview[preview.Count-1].side + maxSideGrowth).ToList();
                if (candidates.Count == 0) { preview.Clear(); message = "No strictly increasing order fits the current pool and size limit."; return; }
                // A rest starts just above the previous cycle baseline; other roles climb toward the pool maximum.
                float target = role == 0 ? floor : Mathf.Lerp(floor, unused[unused.Count - 1].score, 1f / (5 - role));
                var chosen = candidates.OrderBy(e => Mathf.Abs(e.score - target) +
                    (preview.Count >= 2 && e.tall == preview[preview.Count-1].tall && e.tall == preview[preview.Count-2].tall ? 2f : 0f))
                    .ThenBy(e => e.level.id, StringComparer.Ordinal).First();
                preview.Add(chosen); unused.Remove(chosen);
            }
            message = "Preview only. Validate the result before replacing the catalog.";
        }

        private static Entry Measure(LevelData data)
        {
            int w=data.gridDimensions.x, h=data.gridDimensions.y;
            var owners=new Dictionary<Vector2Int,int>();
            for(int i=0;i<data.arrows.Count;i++) foreach(var p in data.arrows[i].occupiedPositions) owners[p]=i;
            var alive=Enumerable.Range(0,data.arrows.Count).ToList();
            int waves=0, removed=0, bends=0; float wrong=0;
            bool IsFree(int i)
            {
                var cells=data.arrows[i].occupiedPositions; var step=cells[0]-cells[1];
                for(var p=cells[0]+step;p.x>=0&&p.x<w&&p.y>=0&&p.y<h;p+=step)
                    if(owners.ContainsKey(p)) return false;
                return true;
            }
            while(alive.Count>0)
            {
                var free=alive.Where(IsFree).ToList();
                if(free.Count==0) throw new InvalidOperationException("Unsolvable level.");
                wrong+=(1f-(float)free.Count/alive.Count)*free.Count;
                removed+=free.Count; waves++;
                foreach(var i in free){foreach(var p in data.arrows[i].occupiedPositions)owners.Remove(p);alive.Remove(i);}
            }
            foreach(var arrow in data.arrows) for(int i=2;i<arrow.occupiedPositions.Count;i++)
                if(arrow.occupiedPositions[i-2]-arrow.occupiedPositions[i-1] != arrow.occupiedPositions[i-1]-arrow.occupiedPositions[i]) bends++;
            return new Entry {level=data,waves=waves,side=Mathf.Max(w,h),count=data.arrows.Count,
                pressure=wrong/Mathf.Max(removed,1),tangle=(float)bends/Mathf.Max(data.arrows.Count,1),tall=h>w};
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
                { message = "Preview contains invalid or duplicate levels."; return; }
            Undo.RecordObject(config, "Generate level config");
            config.levels = preview.Select((e,i)=>new LevelConfig { levelDefinition=e.level, type=(LevelType)(i%5) }).ToList();
            EditorUtility.SetDirty(config); AssetDatabase.SaveAssets();
            message = LevelValidator.CheckConfig(config);
        }
    }
}
