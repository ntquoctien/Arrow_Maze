using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ArrowMaze.Levels.Editor
{
    public enum BatchStopReason { InvalidSettings, Completed, AttemptLimit, TimeLimit, Cancelled }

    [Serializable]
    public sealed class GeneratedLevel
    {
        // In memory only, not an asset.
        public LevelData Data;
        [NonSerialized] public LevelAnalysisResult Analysis; // lost on a domain reload
        public LevelData Exported; // the asset made from Data, if any
        // LevelGenerator.Generate with the same settings and this seed gives the same board.
        public int Seed;
        public bool Repacked;
        public bool Diverse;
        public int Mutations;
    }

    // Each finished attempt is either accepted or counted under the first rule it failed.
    public sealed class LevelGenerationResult
    {
        public BatchStopReason StopReason;
        public string Error; // only for InvalidSettings
        public int RequestedCount, AttemptCount;
        public int RepackedCount;
        public int CoverageMismatchCount, BestOccupied;
        public int IncompleteCount, InvalidGeometryCount, UnsolvableCount, DensityMismatchCount, DifficultyMismatchCount, DuplicateCount;
        public TimeSpan ElapsedTime;
        public readonly List<GeneratedLevel> AcceptedLevels = new();
        public int AcceptedCount => AcceptedLevels.Count;

        // The caller owns the accepted levels.
        public void DestroyLevels()
        {
            foreach (var level in AcceptedLevels) Object.DestroyImmediate(level.Data);
            AcceptedLevels.Clear();
        }
    }

    public static class LevelBatchGenerator
    {
        // isCancelled gets the running result before each attempt. The time limit is also checked inside an attempt.
        public static LevelGenerationResult Generate(LevelGenerationSettings settings, Func<LevelGenerationResult, bool> isCancelled = null)
        {
            var result = new LevelGenerationResult { RequestedCount = settings.LevelCount, Error = settings.Validate() };
            if (result.Error != null) return result;

            var clock = Stopwatch.StartNew();
            bool TimeIsUp() => clock.Elapsed.TotalSeconds >= settings.TimeLimitSeconds;
            var keys = LevelDuplicates.LoadKeys();
            int allowedCells = settings.CountAllowedCells();
            bool compareExtra = settings.VisualDiversity && settings.LevelCount > 1;
            LevelData data = null;
            try
            {
                while (true)
                {
                    if (result.AcceptedCount == settings.LevelCount)
                    {
                        if (!compareExtra || result.AttemptCount >= settings.AttemptLimit || TimeIsUp())
                        {
                            result.StopReason = BatchStopReason.Completed;
                            break;
                        }
                        compareExtra = false; // At most one additional attempt, within the original budget.
                    }
                    if (result.AttemptCount >= settings.AttemptLimit) { result.StopReason = BatchStopReason.AttemptLimit; break; }
                    if (TimeIsUp()) { result.StopReason = BatchStopReason.TimeLimit; break; }
                    if (isCancelled?.Invoke(result) == true) { result.StopReason = BatchStopReason.Cancelled; break; }

                    int seed = LevelSeed(settings.Seed, result.AttemptCount);
                    var paths = LevelGenerator.Generate(settings, seed, out int arrowCount, out bool packed, out int mutations, TimeIsUp);
                    if (paths == null) { result.StopReason = BatchStopReason.TimeLimit; break; }
                    result.AttemptCount++;
                    if (packed) result.RepackedCount++;
                    if (paths.Count != arrowCount) { result.IncompleteCount++; continue; }

                    // One scratch object, replaced only after it is accepted.
                    if (!data)
                    {
                        data = ScriptableObject.CreateInstance<LevelData>();
                        data.hideFlags = HideFlags.HideAndDontSave;
                        data.gridDimensions = new Vector2Int(settings.Width, settings.Height);
                        data.editorShape = settings.Shape;
                        data.editorFullShape = settings.Full;
                    }
                    data.id = $"Generated_{settings.Tier}_{settings.Width}x{settings.Height}_{seed}";
                    if (settings.Full) data.id += "_" + settings.Shape;
                    data.arrows = paths.ConvertAll(p => new ArrowDefinition { occupiedPositions = p });
                    var analysis = LevelAnalyzer.Analyze(data);
                    double density = analysis.OccupiedCellCount / (double)allowedCells;
                    if (analysis.IsGeometryValid) result.BestOccupied = Math.Max(result.BestOccupied, analysis.OccupiedCellCount);
                    if (!analysis.IsGeometryValid) result.InvalidGeometryCount++;
                    else if (!analysis.IsSolvable) result.UnsolvableCount++;
                    else if (settings.Full && (analysis.OccupiedCellCount != allowedCells ||
                        paths.Exists(path => path.Exists(p => !settings.Shape.Active(p, settings.Width) || settings.IsCellAllowed?.Invoke(p) == false))))
                        result.CoverageMismatchCount++;
                    else if (!settings.Full && (density < settings.Profile.MinDensity || density > settings.Profile.MaxDensity)) result.DensityMismatchCount++;
                    else if (analysis.DifficultyTier != settings.Tier) result.DifficultyMismatchCount++;
                    else if (!keys.TryAdd(LevelDuplicates.CanonicalKey(data), data.id)) result.DuplicateCount++;
                    else
                    {
                        result.AcceptedLevels.Add(new GeneratedLevel { Data = data, Analysis = analysis, Seed = seed,
                            Repacked = packed, Mutations = mutations, Diverse = settings.VisualDiversity });
                        data = null;
                        if (result.AcceptedCount > settings.LevelCount) RemoveMostSimilar(result.AcceptedLevels);
                    }
                }
            }
            finally
            {
                if (data) Object.DestroyImmediate(data);
            }
            if (result.AcceptedCount == settings.LevelCount) result.StopReason = BatchStopReason.Completed;
            result.ElapsedTime = clock.Elapsed;
            return result;
        }

        // Removing the board with the largest sum of similarities minimizes the remaining pair mean.
        private static void RemoveMostSimilar(List<GeneratedLevel> levels)
        {
            var metrics = levels.Select(l => new LevelDiversity(l.Data)).ToArray();
            var sums = new double[metrics.Length];
            for (int i = 0; i < metrics.Length; i++)
                for (int j = 0; j < i; j++)
                {
                    double similarity = metrics[i].Similarity(metrics[j]);
                    sums[i] += similarity;
                    sums[j] += similarity;
                }
            int remove = Array.LastIndexOf(sums, sums.Max());
            Object.DestroyImmediate(levels[remove].Data);
            levels.RemoveAt(remove);
        }

        // Depends only on the batch seed and attempt number, so a longer batch starts with the same boards.
        public static int LevelSeed(int batchSeed, int attempt)
        {
            unchecked
            {
                uint h = (uint)batchSeed * 0x9E3779B9u + (uint)attempt;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                return (int)((h ^ (h >> 16)) & 0x7FFFFFFF);
            }
        }
    }
}
