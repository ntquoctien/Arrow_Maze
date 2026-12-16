using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Random = System.Random;

namespace ArrowMaze.Levels.Editor
{
    // Only changes the partition of an already valid board. No cell is created or discarded.
    internal static class ShapePathImprover
    {
        private const int MaxAttempts = 2000, MaxMilliseconds = 15000;
        private static readonly Vector2Int[] Steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        // Returns the number of changes kept, or -1 when stopped. Zero leaves the paths as they were.
        public static int Improve(List<List<Vector2Int>> paths, LevelGenerationSettings settings, Random random, Func<bool> stop)
        {
            var timer = Stopwatch.StartNew();
            var data = ScriptableObject.CreateInstance<LevelData>();
            data.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                data.id = "ShapePreview";
                data.gridDimensions = new Vector2Int(settings.Width, settings.Height);
                data.arrows = paths.ConvertAll(p => new ArrowDefinition { occupiedPositions = p });
                int cells = settings.CountAllowedCells();
                var owner = new Dictionary<Vector2Int, int>();
                for (int i = 0; i < paths.Count; i++)
                    foreach (var p in paths[i])
                        if (settings.IsCellAllowed?.Invoke(p) == false || !owner.TryAdd(p, i)) return 0;

                double density = owner.Count / (double)cells;
                if (settings.Full ? owner.Count != cells :
                    density < settings.Profile.MinDensity || density > settings.Profile.MaxDensity) return 0;
                // Score v0.1 stops counting depth at 10, so a longer chain would make the level harder unseen.
                int depth = 0, depthLimit = int.MaxValue;
                bool Valid()
                {
                    var a = LevelAnalyzer.Analyze(data);
                    depth = a.DependencyDepth;
                    return a.IsGeometryValid && a.DependencyDepth <= depthLimit && a.IsSolvable && a.DifficultyTier == settings.Tier &&
                        a.ArrowCount == paths.Count && a.OccupiedCellCount == owner.Count;
                }
                if (!Valid()) return 0;
                depthLimit = depth;
                var metrics = new LevelDiversity(data);
                double best = Quality(metrics);
                int accepted = 0;

                // Our end takes the prefix or suffix of a neighbor, or reconnects to its own body.
                bool MoveEnd(int i, out int j, out List<Vector2Int> receiver, out List<Vector2Int> remainder)
                {
                    var first = data.arrows[i].occupiedPositions;
                    receiver = new List<Vector2Int>(first);
                    remainder = null;
                    if (random.Next(2) == 0) receiver.Reverse();
                    j = i;
                    int start = random.Next(4);
                    for (int k = 0; k < 4; k++)
                    {
                        var next = receiver[^1] + Steps[(start + k) % 4];
                        if (!owner.TryGetValue(next, out int neighbor)) continue;
                        if (neighbor == i)
                        {
                            // Reconnect the tail to a nonconsecutive cell and flip the intervening run.
                            int pivot = receiver.IndexOf(next);
                            if (pivot >= receiver.Count - 2) continue;
                            receiver.Reverse(pivot + 1, receiver.Count - pivot - 1);
                            break;
                        }
                        var donor = data.arrows[neighbor].occupiedPositions;
                        int cut = donor.IndexOf(next);
                        // Keep at least two donor cells.
                        bool prefix = cut < donor.Count - 2 && (cut < 2 || random.Next(2) == 0);
                        int take = prefix ? cut + 1 : donor.Count - cut;
                        if (donor.Count - take < 2 || receiver.Count + take > settings.MaxArrowLength) continue;
                        for (int n = 0; n < take; n++) receiver.Add(donor[cut + (prefix ? -n : n)]);
                        j = neighbor;
                        remainder = donor.GetRange(prefix ? take : 0, donor.Count - take);
                        break;
                    }
                    if (j == i && receiver[0] == first[0] && receiver[^1] == first[^1]) return false;
                    if (j != i && random.Next(2) == 0) receiver.Reverse();
                    return true;
                }

                // Two links side by side in a 2x2 block turn by 90 degrees. Every cell keeps its number of links, so the arrow count stays.
                bool Flip(int i, out int j, out List<Vector2Int> receiver, out List<Vector2Int> remainder)
                {
                    var a = data.arrows[i].occupiedPositions;
                    receiver = remainder = null;
                    int k = random.Next(a.Count - 1);
                    var step = a[k + 1] - a[k];
                    var side = new Vector2Int(step.y, step.x) * (random.Next(2) == 0 ? 1 : -1);
                    if (!owner.TryGetValue(a[k] + side, out j) || !owner.TryGetValue(a[k + 1] + side, out int other) || other != j) return false;
                    var b = data.arrows[j].occupiedPositions;
                    int w = b.IndexOf(a[k] + side), x = b.IndexOf(a[k + 1] + side);
                    if (Math.Abs(w - x) != 1) return false;
                    if (j == i)
                    {
                        if (x != w + 1) return false; // would close a loop
                        receiver = new List<Vector2Int>(a);
                        int from = Math.Min(k, w) + 1;
                        receiver.Reverse(from, Math.Max(k, w) - from + 1);
                    }
                    else
                    {
                        receiver = a.GetRange(0, k + 1);
                        var tail = a.GetRange(k + 1, a.Count - k - 1);
                        if (w < x)
                        {
                            var start = b.GetRange(0, x);
                            start.Reverse();
                            receiver.AddRange(start);
                            tail.Reverse();
                            tail.AddRange(b.GetRange(x, b.Count - x));
                            remainder = tail;
                        }
                        else
                        {
                            receiver.AddRange(b.GetRange(w, b.Count - w));
                            remainder = b.GetRange(0, w);
                            remainder.AddRange(tail);
                        }
                        if (random.Next(2) == 0) remainder.Reverse();
                    }
                    if (random.Next(2) == 0) receiver.Reverse();
                    return true;
                }

                int budget = Math.Min(MaxAttempts, paths.Count * 20);
                for (int attempt = 0; attempt < budget; attempt++)
                {
                    if (stop?.Invoke() == true) return -1;
                    // Roll back to the original board. A partial result would depend on the speed of the machine.
                    if (timer.ElapsedMilliseconds >= MaxMilliseconds) return 0;
                    int i = random.Next(paths.Count), j;
                    var first = data.arrows[i].occupiedPositions;
                    var signature = LevelDiversity.Signature(first);
                    if (metrics.Shapes[signature] == 1 && !LevelDiversity.Regular(signature) && random.Next(3) != 0) continue;
                    List<Vector2Int> receiver, remainder;
                    if (random.Next(2) == 0 ? !Flip(i, out j, out receiver, out remainder) : !MoveEnd(i, out j, out receiver, out remainder)) continue;
                    if (receiver.Count > settings.MaxArrowLength || remainder?.Count > settings.MaxArrowLength) continue;
                    var second = data.arrows[j].occupiedPositions;
                    data.arrows[i].occupiedPositions = receiver;
                    if (j != i) data.arrows[j].occupiedPositions = remainder;
                    var trial = new LevelDiversity(data);
                    double quality = Quality(trial);
                    if (quality > best && Valid())
                    {
                        best = quality;
                        metrics = trial;
                        accepted++;
                        foreach (var p in receiver) owner[p] = i;
                        if (j != i) foreach (var p in remainder) owner[p] = j;
                    }
                    else
                    {
                        data.arrows[i].occupiedPositions = first;
                        if (j != i) data.arrows[j].occupiedPositions = second;
                    }
                }
                for (int i = 0; i < paths.Count; i++) paths[i] = data.arrows[i].occupiedPositions;
                return accepted;
            }
            finally { UnityEngine.Object.DestroyImmediate(data); }
        }

        private static double Quality(LevelDiversity m)
        {
            double balance = 0;
            foreach (int n in m.Directions.Values) balance -= Math.Pow(n / (double)m.Count, 2);
            return 2 * m.Shapes.Count / (double)m.Count + m.LengthDiversity + balance - m.Local - 2 * m.Zigzag - m.Dominant - 3 * m.Parallel;
        }
    }
}
