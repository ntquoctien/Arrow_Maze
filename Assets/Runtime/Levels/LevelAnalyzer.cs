using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ArrowMaze.Levels
{
    public enum DifficultyTier { Easy, Normal, Hard, SuperHard }

    // Arrow numbers in the index lists are positions in LevelData.arrows, starting at 0. Error texts start at 1.
    public sealed class LevelAnalysisResult
    {
        public bool IsGeometryValid;
        public bool IsSolvable;
        public readonly List<string> ValidationErrors = new();
        // Every arrow named by an error, for highlighting.
        public readonly SortedSet<int> ErrorArrows = new();
        public readonly List<int> SelfBlockedArrows = new();
        public readonly List<int> CyclicArrows = new();

        // Set once the geometry is valid.
        public int ArrowCount, OccupiedCellCount, InitialFreeCount;
        public double MeanBends, BoardDensity;
        // Mean share of each arrow cell's four sides touching another arrow cell or the board edge. Ignores empty space outside a shape.
        public double Compactness;

        // For an unsolvable level these two stop where the solver got stuck.
        public readonly List<int> WaveSizes = new();
        public readonly List<int> SolutionOrder = new();

        // Set only for a solvable level.
        public int DependencyDepth;
        public double WavePressure;
        // Valid exits only. The runtime queue of blocked arrows is not modeled.
        public int? MinimumSuccessfulMoves;
        public double? DifficultyScore;
        public DifficultyTier? DifficultyTier;
    }

    public static class LevelAnalyzer
    {
        public static LevelAnalysisResult Analyze(LevelData data)
        {
            var result = new LevelAnalysisResult();
            var owners = new Dictionary<Vector2Int, int>();
            CheckGeometry(data, owners, result);
            if (result.ValidationErrors.Count > 0) return result;

            result.IsGeometryValid = true;
            result.ArrowCount = data.arrows.Count;
            result.OccupiedCellCount = owners.Count;
            result.BoardDensity = owners.Count / ((double)data.gridDimensions.x * data.gridDimensions.y);
            result.MeanBends = (double)data.arrows.Sum(a => Bends(a.occupiedPositions)) / data.arrows.Count;
            result.Compactness = Compactness(owners, data.gridDimensions);
            Solve(data, owners, result);
            if (!result.IsSolvable) return result;

            result.DependencyDepth = result.WaveSizes.Count;
            result.MinimumSuccessfulMoves = result.ArrowCount;
            var score = Score(result.DependencyDepth, result.WavePressure, result.MeanBends, result.Compactness, result.ArrowCount);
            result.DifficultyScore = score;
            result.DifficultyTier = TierOf(score);
            return result;
        }

        // Difficulty Score v0.2, see document 64. Depth and arrow count use a log scale so large boards keep apart.
        public static double Score(int depth, double pressure, double meanBends, double compactness, int arrowCount)
        {
            static double Clamp01(double x) => Math.Min(1, Math.Max(0, x));
            return 100 * (.30 * Clamp01(Math.Log(Math.Max(1, depth)) / Math.Log(60))
                + .15 * pressure
                + .35 * Clamp01(Math.Log(Math.Max(3, arrowCount) / 3d) / Math.Log(200 / 3d))
                + .10 * Clamp01(meanBends / 5)
                + .10 * Clamp01((compactness - .50) / .45));
        }

        public static DifficultyTier TierOf(double score) =>
            score < 22 ? DifficultyTier.Easy : score < 41 ? DifficultyTier.Normal
            : score < 54 ? DifficultyTier.Hard : DifficultyTier.SuperHard;

        private static void CheckGeometry(LevelData data, Dictionary<Vector2Int, int> owners, LevelAnalysisResult result)
        {
            var errors = result.ValidationErrors;
            void AddError(int arrow, string text)
            {
                errors.Add(text);
                result.ErrorArrows.Add(arrow);
            }
            if (!data) { errors.Add("Chưa có level."); return; }
            var size = data.gridDimensions;
            if (size.x <= 0 || size.y <= 0) { errors.Add("Kích thước lưới không hợp lệ."); return; }
            if (data.arrows == null || data.arrows.Count == 0) { errors.Add("Cần vẽ ít nhất một mũi tên."); return; }
            for (int i = 0; i < data.arrows.Count; i++)
            {
                var cells = data.arrows[i]?.occupiedPositions;
                if (cells == null || cells.Count < 2) { AddError(i, $"Mũi tên {i+1} cần ít nhất 2 ô."); continue; }
                for (int j = 0; j < cells.Count; j++)
                {
                    var p = cells[j];
                    if (!Inside(p, size)) AddError(i, $"Mũi tên {i+1} nằm ngoài lưới tại ô {p}.");
                    else if (!owners.TryAdd(p, i)) AddError(i, $"Mũi tên {i+1} đè lên ô {p} đã có mũi tên {owners[p]+1}.");
                    if (j > 0 && (cells[j-1] - p).sqrMagnitude != 1)
                        AddError(i, $"Mũi tên {i+1} bị đứt đoạn tại ô {p}.");
                }
            }
        }

        private static void Solve(LevelData data, Dictionary<Vector2Int, int> owners, LevelAnalysisResult result)
        {
            var arrows = data.arrows;
            // Remove a whole wave at once. With immutable paths, waves equal dependency depth.
            var remaining = Enumerable.Range(0, arrows.Count).ToList();
            double pressure = 0;
            while (remaining.Count > 0)
            {
                var wave = remaining.FindAll(i => !Blockers(arrows[i].occupiedPositions, data.gridDimensions, owners).Any());
                if (wave.Count == 0) break;
                result.WaveSizes.Add(wave.Count);
                pressure += wave.Count * (1 - (double)wave.Count / remaining.Count);
                foreach (var i in wave)
                    foreach (var p in arrows[i].occupiedPositions) owners.Remove(p);
                remaining.RemoveAll(wave.Contains);
                result.SolutionOrder.AddRange(wave);
            }
            if (result.WaveSizes.Count > 0) result.InitialFreeCount = result.WaveSizes[0];
            result.IsSolvable = remaining.Count == 0;
            if (result.IsSolvable) { result.WavePressure = pressure / arrows.Count; return; }

            result.ValidationErrors.Add($"Không giải được: còn {remaining.Count} mũi tên bị kẹt.");
            var blockers = remaining.ToDictionary(i => i,
                i => new HashSet<int>(Blockers(arrows[i].occupiedPositions, data.gridDimensions, owners)));
            foreach (var i in remaining)
                if (blockers[i].Remove(i)) result.SelfBlockedArrows.Add(i);
            // An arrow is in a cycle when following its blockers leads back to it. Others are only waiting behind one.
            foreach (var i in remaining)
            {
                var seen = new HashSet<int>();
                var next = new Stack<int>(blockers[i]);
                while (next.Count > 0)
                {
                    var b = next.Pop();
                    if (!seen.Add(b)) continue;
                    foreach (var n in blockers[b]) next.Push(n);
                }
                if (seen.Contains(i)) result.CyclicArrows.Add(i);
            }
            result.ErrorArrows.UnionWith(result.SelfBlockedArrows);
            result.ErrorArrows.UnionWith(result.CyclicArrows);
            static string Names(List<int> list) => string.Join(", ", list.Select(i => i + 1));
            if (result.SelfBlockedArrows.Count > 0)
                result.ValidationErrors.Add($"Tự chặn đường bay của chính mình: mũi tên {Names(result.SelfBlockedArrows)}.");
            if (result.CyclicArrows.Count > 0)
                result.ValidationErrors.Add($"Chặn lẫn nhau thành vòng: mũi tên {Names(result.CyclicArrows)}.");
        }

        // Same ray as GridSystem.Scan: from the head to the board edge, own body included.
        private static IEnumerable<int> Blockers(List<Vector2Int> path, Vector2Int size, Dictionary<Vector2Int, int> owners)
        {
            var step = path[0] - path[1];
            for (var p = path[0] + step; Inside(p, size); p += step)
                if (owners.TryGetValue(p, out var owner)) yield return owner;
        }

        private static bool Inside(Vector2Int p, Vector2Int size) => p.x >= 0 && p.y >= 0 && p.x < size.x && p.y < size.y;

        private static double Compactness(Dictionary<Vector2Int, int> owners, Vector2Int size)
        {
            int sides = 0;
            foreach (var p in owners.Keys)
                foreach (var d in Sides)
                    if (!Inside(p + d, size) || owners.ContainsKey(p + d)) sides++;
            return sides / (4d * owners.Count);
        }

        private static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        private static int Bends(List<Vector2Int> path)
        {
            int bends = 0;
            for (int i = 2; i < path.Count; i++)
                if (path[i-2] - path[i-1] != path[i-1] - path[i]) bends++;
            return bends;
        }
    }
}
