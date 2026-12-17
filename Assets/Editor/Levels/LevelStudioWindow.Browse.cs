using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Pool and Campaign tabs. Both only read.
    public sealed partial class LevelStudioWindow
    {
        private const string ConfigPath = "Assets/Levels/LevelConfig.asset";
        private static readonly string[] SortNames = { "Tên", "Điểm thấp đến cao", "Điểm cao đến thấp" };

        [SerializeField] private string search = "";
        [SerializeField] private int tierFilter, sort, campaignIndex;
        [SerializeField] private int poolPage;
        private const int PoolPageSize = 50;
        [SerializeField] private LevelData poolLevel;
        [NonSerialized] private List<LevelData> pool; // null until read, and after any project change
        private Vector2 poolScroll, campaignScroll;

        private void DrawPoolTab()
        {
            pool ??= AssetDatabase.FindAssets("t:LevelData", new[] { "Assets/Levels" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<LevelData>).ToList();
            var picked = poolLevel;
            DrawBrowser(DrawPoolList, picked, "Chọn một level trong danh sách để xem trước.", () => DrawAssetActions(picked));
        }

        private void DrawPoolList()
        {
            search = EditorGUILayout.TextField(new GUIContent("Tìm theo tên", "Gõ một phần tên level"), search);
            tierFilter = EditorGUILayout.Popup("Lọc theo độ khó", tierFilter, TierFilterNames);
            sort = EditorGUILayout.Popup("Sắp xếp theo", sort, SortNames);
            var found = pool.Where(l => l && $"{l.name} {l.id}".IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                && (tierFilter == 0 || (int?)AnalysisOf(l).DifficultyTier == tierFilter - 1));
            double Score(LevelData l) => AnalysisOf(l).DifficultyScore ?? -1;
            var shown = (sort == 0 ? found.OrderBy(l => l.name, StringComparer.Ordinal)
                : sort == 1 ? found.OrderBy(Score) : found.OrderByDescending(Score)).ToList();
            EditorGUILayout.LabelField($"{shown.Count}/{pool.Count} level. Dấu * là có thay đổi chưa lưu.", EditorStyles.miniLabel);
            int pageCount = Math.Max(1, (shown.Count + PoolPageSize - 1) / PoolPageSize);
            poolPage = Mathf.Clamp(poolPage, 0, pageCount - 1);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Trang trước")) poolPage = Mathf.Max(0, poolPage - 1);
            EditorGUILayout.LabelField($"{poolPage + 1}/{pageCount}", GUILayout.Width(70));
            if (GUILayout.Button("Trang sau")) poolPage = Mathf.Min(pageCount - 1, poolPage + 1);
            EditorGUILayout.EndHorizontal();
            var page = shown.Skip(poolPage * PoolPageSize).Take(PoolPageSize).ToList();
            poolScroll = EditorGUILayout.BeginScrollView(poolScroll);
            int index = page.IndexOf(poolLevel);
            int next = GUILayout.SelectionGrid(index, page.Select(l => RowText(l)).ToArray(), 1, rowStyle, GUILayout.Width(SideWidth - 20));
            if (next != index && next >= 0 && next < page.Count) poolLevel = page[next];
            EditorGUILayout.EndScrollView();
        }

        private void DrawAssetActions(LevelData data)
        {
            DrawTestButton(data);
            if (GUILayout.Button(new GUIContent("Mở để chỉnh sửa", "Mở level trong tab Chỉnh sửa thủ công"), GUILayout.Height(28)))
            {
                Open(data);
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button("Hiện file trong Project")) EditorGUIUtility.PingObject(data);
        }

        private void DrawCampaignTab()
        {
            var config = AssetDatabase.LoadAssetAtPath<LevelConfigSO>(ConfigPath);
            if (!config)
            {
                EditorGUILayout.HelpBox("Không tìm thấy " + ConfigPath, MessageType.Error);
                return;
            }
            var picked = config.GetLevelByIndex(campaignIndex)?.levelDefinition;
            DrawBrowser(() => DrawCampaignList(config), picked, "Chọn một mục trong danh sách để xem trước.", () => DrawAssetActions(picked));
        }

        private void DrawCampaignList(LevelConfigSO config)
        {
            var entries = config.levels.Select(e => e?.levelDefinition).ToList();
            EditorGUILayout.HelpBox("Tab này chỉ để xem. Muốn đổi thứ tự hoặc thêm level, hãy sửa LevelConfig trong Inspector.", MessageType.Info);
            if (GUILayout.Button("Chọn LevelConfig để mở trong Inspector")) Selection.activeObject = config;
            if (EditorUtility.IsDirty(config))
                EditorGUILayout.HelpBox("LevelConfig đang có thay đổi chưa lưu.", MessageType.Warning);
            // Same rule as LevelValidator.CheckConfig: one ID, one entry.
            var repeated = entries.Select((l, i) => (l, i)).Where(e => e.l).GroupBy(e => e.l.id).Where(g => g.Count() > 1).ToList();
            foreach (var g in repeated)
                EditorGUILayout.HelpBox($"Level bị lặp: mục {string.Join(", ", g.Select(e => e.i + 1))} cùng dùng \"{g.Key}\". Hãy đổi một mục trong LevelConfig.", MessageType.Warning);
            EditorGUILayout.LabelField($"{entries.Count} mục, theo thứ tự chơi", EditorStyles.miniLabel);
            campaignScroll = EditorGUILayout.BeginScrollView(campaignScroll);
            campaignIndex = GUILayout.SelectionGrid(campaignIndex, entries.Select((l, i) => l
                ? RowText(l, $"{i + 1}. ", repeated.Any(g => g.Key == l.id) ? "  <b>(bị lặp)</b>" : "")
                : $"{i + 1}. <b>Thiếu LevelData</b>").ToArray(), 1, rowStyle, GUILayout.Width(SideWidth - 20));
            EditorGUILayout.EndScrollView();
        }
    }
}
