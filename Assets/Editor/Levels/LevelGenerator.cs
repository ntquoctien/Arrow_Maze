using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Builds one board in reverse: the last arrow placed is the first to leave. Method and weights: Research 04 v0.1 and 08.
    // Same settings and seed give the same board. LevelAnalyzer has the final word on validity and tier.
    public static class LevelGenerator
    {
        public static int Budget(double density, int cells) => (int)Math.Round(density * cells);

        // Paths are head first. Fewer paths than arrowCount means no legal head was left.
        // Returns null when shouldStop asks to abandon the board. Settings must pass Validate.
        public static List<List<Vector2Int>> Generate(LevelGenerationSettings settings, int seed, out int arrowCount, Func<bool> shouldStop = null)
            => Generate(settings, seed, out arrowCount, out _, out _, shouldStop);

        internal static List<List<Vector2Int>> Generate(LevelGenerationSettings settings, int seed, out int arrowCount, out bool packed, out int mutations, Func<bool> shouldStop)
        {
            packed = false;
            mutations = 0;
            var random = new System.Random(seed);
            arrowCount = settings.ArrowCountMax > settings.ArrowCount
                ? random.Next(settings.ArrowCount, settings.ArrowCountMax + 1) : settings.ArrowCount;
            var board = new Board(settings, random, arrowCount);
            if (!board.PlaceArrows(shouldStop) || !board.ExtendTails(shouldStop)) return null;
            if (settings.Full && !board.PackRemainder(shouldStop)) return null;
            packed = board.Repacked;
            var paths = board.Paths.ConvertAll(path => path.ConvertAll(c => new Vector2Int(c % settings.Width, c / settings.Width)));
            if (settings.VisualDiversity && paths.Count == arrowCount)
            {
                mutations = ShapePathImprover.Improve(paths, settings, random, shouldStop);
                if (mutations < 0) return null;
            }
            return paths;
        }

        // Cells are y * width + x.
        private sealed class Board
        {
            public readonly List<List<int>> Paths = new();
            public bool Repacked { get; private set; }
            private readonly LevelGenerationProfile profile;
            private readonly bool challenge;
            private readonly bool diverse;
            private readonly Dictionary<string, int> frequencies = new();
            private readonly int[] directions = new int[4];
            private readonly System.Random random;
            private readonly int width, height, arrowCount, maxLength, candidates, stageACells, finalCells;
            private readonly bool[] allowed;
            private readonly int[] occupancy; // arrow index, or -1
            private readonly List<int>[] neighbors;
            private readonly List<int>[] rayWatchers; // arrows whose exit ray crosses the cell, in insertion order
            private readonly bool[] isFree;
            private readonly int[] dependencyHeight; // stage A only
            private readonly int[] seenStamp; // per arrow
            private readonly int[] usedStamp; // per cell: path and own ray of the current candidate
            private int stamp, filled;

            public Board(LevelGenerationSettings s, System.Random random, int arrowCount)
            {
                this.random = random;
                this.arrowCount = arrowCount;
                profile = s.Profile;
                challenge = s.ChallengeActive;
                diverse = s.VisualDiversity;
                width = s.Width;
                height = s.Height;
                maxLength = s.MaxArrowLength;
                candidates = s.CandidatesPerArrow;
                int total = width * height, allowedCells = s.CountAllowedCells();
                stageACells = s.Full ? Math.Max(2 * arrowCount, Budget(.45, allowedCells)) : Budget(profile.StageADensity, allowedCells);
                finalCells = s.Full ? allowedCells : Budget(profile.TargetDensity, allowedCells);
                allowed = new bool[total];
                occupancy = new int[total];
                neighbors = new List<int>[total];
                rayWatchers = new List<int>[total];
                usedStamp = new int[total];
                for (int c = 0; c < total; c++)
                {
                    int x = c % width, y = c / width;
                    allowed[c] = s.IsCellAllowed == null || s.IsCellAllowed(new Vector2Int(x, y));
                    occupancy[c] = -1;
                    rayWatchers[c] = new List<int>();
                    var near = neighbors[c] = new List<int>(4);
                    if (x + 1 < width) near.Add(c + 1);
                    if (x > 0) near.Add(c - 1);
                    if (y + 1 < height) near.Add(c + width);
                    if (y > 0) near.Add(c - width);
                }
                isFree = new bool[arrowCount];
                dependencyHeight = new int[arrowCount];
                seenStamp = new int[arrowCount];
            }

            private bool IsOpen(int cell) => allowed[cell] && occupancy[cell] < 0;

            // One bounded repack if safe extension stalls. Split identical runs into N strips.
            public bool PackRemainder(Func<bool> shouldStop)
            {
                if (filled == finalCells && Paths.Count == arrowCount) return true;
                bool transpose = random.Next(2) == 0;
                int w = transpose ? height : width, h = transpose ? width : height;
                bool flip = random.Next(2) == 0;
                int Cell(int x, int y)
                {
                    if (flip) x = w - 1 - x;
                    return transpose ? x * width + y : y * width + x;
                }
                var strips = new List<(int x, int y, int length, int rows)>();
                for (int y = 0; y < h;)
                {
                    int rows = Math.Min(2, h - y);
                    // At 3x scale a pixel boundary can fall between the two rows.
                    if (rows == 2)
                        for (int x = 0; x < w; x++)
                            if (allowed[Cell(x, y)] != allowed[Cell(x, y + 1)]) { rows = 1; break; }
                    for (int x = 0; x < w;)
                    {
                        if (!allowed[Cell(x, y)]) { x++; continue; }
                        int start = x;
                        while (x < w && allowed[Cell(x, y)]) x++;
                        strips.Add((start, y, x - start, rows));
                    }
                    y += rows;
                }
                if (strips.Count > arrowCount) return true;
                while (strips.Count < arrowCount)
                {
                    if (shouldStop?.Invoke() == true) return false;
                    var options = strips.FindAll(s => s.length * s.rows >= 4);
                    if (options.Count == 0) return true;
                    var s = options[random.Next(options.Count)];
                    // Splitting a uniformly selected strip repeatedly produces many dominoes.
                    if (diverse)
                        for (int j = 0; j < 2; j++)
                        {
                            var other = options[random.Next(options.Count)];
                            if (other.length > s.length) s = other;
                        }
                    int min = 3 - s.rows;
                    int cut = random.Next(min, s.length - min + 1);
                    strips.Remove(s);
                    strips.Add((s.x, s.y, cut, s.rows));
                    strips.Add((s.x + cut, s.y, s.length - cut, s.rows));
                }
                var packed = new List<List<int>>();
                foreach (var s in strips)
                {
                    if (s.length * s.rows > maxLength) return true;
                    var path = new List<int>();
                    // Row snake exits left, column snake exits up. Flips apply to the whole board.
                    double snakeChance = challenge ? .85 : profile.TurnProbability;
                    if (diverse && s.length >= 3) snakeChance *= .4;
                    if (s.rows == 2 && (s.length == 1 || random.NextDouble() < snakeChance))
                        for (int i = 0; i < s.length; i++)
                        {
                            path.Add(Cell(s.x + i, s.y + 1 - i % 2));
                            path.Add(Cell(s.x + i, s.y + i % 2));
                        }
                    else
                        for (int j = 0; j < s.rows; j++)
                            for (int i = 0; i < s.length; i++)
                                path.Add(Cell(s.x + (j == 0 ? i : s.length - 1 - i), s.y + j));
                    packed.Add(path);
                }
                Paths.Clear();
                Paths.AddRange(packed);
                Repacked = true;
                return true;
            }

            // Cells from the head to the board edge. step is head minus second cell.
            private IEnumerable<int> Ray(int head, int step)
            {
                int x = head % width, y = head / width;
                int length = step == 1 ? width - 1 - x : step == -1 ? x : step > 0 ? height - 1 - y : y;
                for (int i = 1; i <= length; i++) yield return head + i * step;
            }

            private bool IsRayClear(int head, int step)
            {
                foreach (var c in Ray(head, step)) if (occupancy[c] >= 0) return false;
                return true;
            }

            // Stage A. False only when stopped.
            public bool PlaceArrows(Func<bool> shouldStop)
            {
                int depth = 0, freeCount = 0;
                var heads = new List<(int head, int second)>();
                var blocked = new List<int>();
                for (int i = 0; i < arrowCount; i++)
                {
                    if (shouldStop?.Invoke() == true) return false;
                    heads.Clear();
                    for (int head = 0; head < occupancy.Length; head++)
                        if (IsOpen(head))
                            foreach (var second in neighbors[head])
                                if (IsOpen(second) && IsRayClear(head, head - second)) heads.Add((head, second));
                    if (heads.Count == 0) return true;

                    int left = arrowCount - i;
                    double meanLength = (stageACells - filled) / (double)left;
                    // Keep two cells for every arrow still to come.
                    int cap = Math.Min(maxLength, stageACells - filled - LevelGenerationSettings.MinLength * (left - 1));
                    int targetDepth = challenge ? (profile.Tier == DifficultyTier.Hard ? 7 : 11) : profile.TargetDepth;
                    double targetFree = challenge ? (profile.Tier == DifficultyTier.Hard ? .20 : .15) : profile.TargetFreeRatio;
                    double goalDepth = Math.Max(1, Math.Round(targetDepth * (i + 1) / (double)arrowCount));
                    double goalFree = Math.Max(1, Math.Round(targetFree * (i + 1)));
                    List<int> best = null;
                    double bestRank = double.NegativeInfinity;
                    int bestHeight = 0;
                    for (int n = 0; n < candidates; n++)
                    {
                        var (head, second) = heads[random.Next(heads.Count)];
                        int length = Math.Max(LevelGenerationSettings.MinLength,
                            Math.Min(cap, (int)Math.Round(meanLength * (.5 + random.NextDouble()))));
                        var path = Walk(head, second, length);
                        CollectBlocked(path, blocked);
                        int newHeight = 1, newlyBlocked = 0;
                        foreach (var j in blocked)
                        {
                            newHeight = Math.Max(newHeight, dependencyHeight[j] + 1);
                            if (isFree[j]) newlyBlocked++;
                        }
                        int newDepth = Math.Max(depth, newHeight);
                        double rank = -1.1 * Math.Abs(newDepth - goalDepth) - .8 * Math.Abs(freeCount + 1 - newlyBlocked - goalFree)
                            - .55 * Math.Abs(path.Count - meanLength) + .1 * blocked.Count + .8 * random.NextDouble();
                        if (diverse)
                        {
                            string signature = Signature(path);
                            frequencies.TryGetValue(signature, out int repeats);
                            double scarcity = path.Count <= 3 ? .12 : .55;
                            rank -= scarcity * Math.Log(1 + repeats) + .12 * directions[Heading(path)];
                            if (LevelDiversity.Regular(signature)) rank -= .8;
                            int tail = path[^1];
                            rank += .08 * (Math.Abs(tail % width - head % width) + Math.Abs(tail / width - head / width));
                        }
                        if (newDepth < targetDepth) rank += .15 * newHeight;
                        if (challenge)
                        {
                            // Leave room for future blockers, especially on the first few insertions.
                            int runway = 0;
                            foreach (int c in Ray(head, head - second)) if (allowed[c]) runway++;
                            rank += .28 * Math.Min(6, runway) + .25 * blocked.Count
                                + 1.6 * Math.Min(newlyBlocked, Math.Max(0, freeCount + 1 - goalFree))
                                - .9 * Math.Abs(newDepth - goalDepth);
                        }
                        if (rank <= bestRank) continue;
                        bestRank = rank;
                        best = path;
                        bestHeight = newHeight;
                    }

                    CollectBlocked(best, blocked);
                    foreach (var j in blocked)
                        if (isFree[j]) { isFree[j] = false; freeCount--; }
                    isFree[i] = true;
                    freeCount++;
                    dependencyHeight[i] = bestHeight;
                    depth = Math.Max(depth, bestHeight);
                    Paths.Add(best);
                    if (diverse)
                    {
                        string key = Signature(best);
                        frequencies[key] = frequencies.TryGetValue(key, out int n) ? n + 1 : 1;
                        directions[Heading(best)]++;
                    }
                    filled += best.Count;
                    foreach (var c in best) occupancy[c] = i;
                    foreach (var c in Ray(best[0], best[0] - best[1])) rayWatchers[c].Add(i);
                }
                return true;
            }

            private string Signature(List<int> path) =>
                LevelDiversity.Signature(path.ConvertAll(c => new Vector2Int(c % width, c / width)));

            private int Heading(List<int> path)
            {
                int step = path[0] - path[1];
                return step == 1 ? 0 : step == width ? 1 : step == -1 ? 2 : 3;
            }

            // Random walk from the second cell. Avoids occupied cells, its own path and exit ray.
            private List<int> Walk(int head, int second, int length)
            {
                double turnChance = diverse ? .12 + .76 * random.NextDouble() : profile.TurnProbability;
                stamp++;
                usedStamp[head] = usedStamp[second] = stamp;
                foreach (var c in Ray(head, head - second)) usedStamp[c] = stamp;
                var path = new List<int>(length) { head, second };
                var turns = new List<int>(3);
                while (path.Count < length)
                {
                    int cell = path[^1], straight = 2 * cell - path[^2];
                    bool canGoStraight = false;
                    turns.Clear();
                    foreach (var c in neighbors[cell])
                    {
                        if (!IsOpen(c) || usedStamp[c] == stamp) continue;
                        if (c == straight) canGoStraight = true;
                        else turns.Add(c);
                    }
                    if (!canGoStraight && turns.Count == 0) break;
                    int next = turns.Count > 0 && (!canGoStraight || random.NextDouble() < turnChance)
                        ? turns[random.Next(turns.Count)] : straight;
                    path.Add(next);
                    usedStamp[next] = stamp;
                }
                return path;
            }

            private void CollectBlocked(List<int> path, List<int> blocked)
            {
                blocked.Clear();
                stamp++;
                foreach (var c in path)
                    foreach (var j in rayWatchers[c])
                        if (seenStamp[j] != stamp) { seenStamp[j] = stamp; blocked.Add(j); }
            }

            // Stage B. Arrow i may only enter cells watched by arrows placed before it, so the reverse order still solves the board.
            // Skipped when stage A fell short. False only when stopped.
            public bool ExtendTails(Func<bool> shouldStop)
            {
                while (Paths.Count == arrowCount && filled < finalCells)
                {
                    if (shouldStop?.Invoke() == true) return false;
                    int arrow = -1, cell = -1;
                    double bestRank = double.NegativeInfinity;
                    for (int i = 0; i < arrowCount; i++)
                    {
                        var path = Paths[i];
                        if (path.Count >= maxLength) continue;
                        int tail = path[^1], straight = 2 * tail - path[^2];
                        foreach (var c in neighbors[tail])
                        {
                            var watchers = rayWatchers[c];
                            if (!IsOpen(c) || watchers.Count > 0 && watchers[^1] >= i) continue;
                            int newlyBlocked = 0;
                            foreach (var j in watchers) if (isFree[j]) newlyBlocked++;
                            double rank = (c != straight ? .45 : 0) + .35 * newlyBlocked + .05 * watchers.Count + random.NextDouble();
                            if (diverse && c != straight)
                            {
                                rank -= .31;
                                if (path.Count >= 4 && tail - path[^2] != path[^2] - path[^3] &&
                                    path[^2] - path[^3] != path[^3] - path[^4]) rank -= .32;
                            }
                            if (challenge) rank += .9 * newlyBlocked + .12 * watchers.Count
                                + (c != straight ? .12 : 0) + .02 * path.Count;
                            if (rank <= bestRank) continue;
                            bestRank = rank;
                            arrow = i;
                            cell = c;
                        }
                    }
                    if (arrow < 0) return true;
                    Paths[arrow].Add(cell);
                    occupancy[cell] = arrow;
                    foreach (var j in rayWatchers[cell]) isFree[j] = false;
                    filled++;
                }
                return true;
            }
        }
    }
}
