using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Geometry only. Call on a validated board; neither colors nor the difficulty formula enter these metrics.
    public sealed class LevelDiversity
    {
        public readonly Dictionary<string, int> Shapes = new();
        public readonly Dictionary<int, int> Lengths = new(), Directions = new(), Bends = new();
        public readonly int[] Counts = new int[4], Unique = new int[4];
        private readonly Dictionary<Vector2Int, int> spatial = new();
        // Parallel: share of cells where two lines run straight side by side for at least four cells.
        public readonly double Dominant, Zigzag, Local, Parallel, LengthDiversity, ShapeDiversity;
        public readonly int Count;

        public static int Group(int length) => length <= 3 ? 0 : length <= 6 ? 1 : length <= 10 ? 2 : 3;

        // The first segment defines the axis. Mirror so that the first turn is always L.
        // Keep head/tail order: reversing a path changes the gameplay arrow.
        public static string Signature(List<Vector2Int> path)
        {
            var turns = new char[path.Count - 2];
            int mirror = 0;
            for (int i = 2; i < path.Count; i++)
            {
                var a = path[i - 1] - path[i - 2];
                var b = path[i] - path[i - 1];
                int cross = a.x * b.y - a.y * b.x;
                if (mirror == 0) mirror = cross;
                turns[i - 2] = cross == 0 ? 'F' : cross == mirror ? 'L' : 'R';
            }
            return new string(turns);
        }

        // Four consecutive regular turns, stairs (LRLR) or a strip snake (LLRR and rotations).
        public static bool Regular(string turns)
        {
            for (int i = 3; i < turns.Length; i++)
            {
                char a = turns[i - 3], b = turns[i - 2], c = turns[i - 1], d = turns[i];
                if (a == 'F' || b == 'F' || c == 'F' || d == 'F') continue;
                if ((a == c && b == d && a != b) || (a != c && b != d)) return true;
            }
            return false;
        }

        public static int Direction(Vector2Int v) => v.x > 0 ? 0 : v.y > 0 ? 1 : v.x < 0 ? 2 : 3;
        private static void Add<T>(Dictionary<T, int> histogram, T key) =>
            histogram[key] = histogram.TryGetValue(key, out int n) ? n + 1 : 1;

        public LevelDiversity(LevelData data)
        {
            Count = data.arrows.Count;
            var owners = new Dictionary<Vector2Int, int>();
            var signatures = new string[Count];
            var regular = new bool[Count];
            var pairs = new HashSet<(int, int)>();
            var order = new Dictionary<Vector2Int, int>();
            int repeats = 0;
            for (int i = 0; i < Count; i++)
            {
                var path = data.arrows[i].occupiedPositions;
                string signature = signatures[i] = Signature(path);
                regular[i] = Regular(signature);
                int group = Group(path.Count);
                Counts[group]++;
                if (!Shapes.ContainsKey(signature)) Unique[group]++;
                Add(Shapes, signature);
                Add(Lengths, path.Count);
                Add(Bends, signature.Count(c => c != 'F'));
                Add(Directions, Direction(path[0] - path[1]));
                for (int j = 0; j < path.Count; j++)
                {
                    var p = path[j];
                    spatial[p] = j == 0 ? 4 + Direction(p - path[1]) : Direction(path[j - 1] - p);
                    owners[p] = i;
                    order[p] = j;
                    foreach (var step in Neighbors)
                        if (owners.TryGetValue(p + step, out int other) && other != i && pairs.Add((other, i)) &&
                            (signatures[other] == signature || regular[i] && regular[other])) repeats++;
                }
            }
            bool Linked(Vector2Int p, Vector2Int q) => owners.TryGetValue(p, out int a) && owners.TryGetValue(q, out int b) &&
                a == b && Math.Abs(order[p] - order[q]) == 1;
            var sideBySide = new HashSet<Vector2Int>();
            foreach (var p in owners.Keys)
                for (int axis = 0; axis < 2; axis++)
                {
                    var along = axis == 0 ? Vector2Int.right : Vector2Int.up;
                    var side = axis == 0 ? Vector2Int.up : Vector2Int.right;
                    bool Rung(int n) => Linked(p + along * n, p + along * (n + 1)) && Linked(p + along * n + side, p + along * (n + 1) + side);
                    if (!Rung(0) || !Rung(1) || !Rung(2)) continue;
                    for (int n = 0; n < 4; n++) { sideBySide.Add(p + along * n); sideBySide.Add(p + along * n + side); }
                }
            Parallel = sideBySide.Count / (double)owners.Count;
            Dominant = Shapes.Values.Max() / (double)Count;
            Zigzag = regular.Count(value => value) / (double)Count;
            Local = repeats / (double)Math.Max(1, pairs.Count);
            // Equal weight for non-empty groups. Two-cell arrows have only one possible signature.
            ShapeDiversity = Enumerable.Range(0, 4).Where(g => Counts[g] > 0)
                .Average(g => Unique[g] / (double)Counts[g]);
            LengthDiversity = 1 - Lengths.Values.Sum(n => n * (double)n) / (Count * (double)Count);
        }

        private static readonly Vector2Int[] Neighbors = { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };

        public double Similarity(LevelDiversity other)
        {
            double Overlap<T>(Dictionary<T, int> a, Dictionary<T, int> b) => a.Sum(kv =>
                b.TryGetValue(kv.Key, out int n) ? Math.Min(kv.Value / (double)Count, n / (double)other.Count) : 0);
            int same = spatial.Count(kv => other.spatial.TryGetValue(kv.Key, out int v) && v == kv.Value);
            return (Overlap(Shapes, other.Shapes) + Overlap(Lengths, other.Lengths) + Overlap(Directions, other.Directions)
                + same / (double)Math.Max(spatial.Count, other.spatial.Count)) / 4;
        }
    }
}
