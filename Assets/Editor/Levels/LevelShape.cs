using System;
using System.Linq;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public static class LevelShape
    {
        // Research 10, top to bottom. Each pixel occupies a 2x2 block.
        private static readonly string[][] Rows =
        {
            Array.Empty<string>(),
            new[] { ".##..##.", "########", "########", "########", ".######.", "..####..", "...##...", "........" },
            new[] { "...##...", "..####..", ".######.", "########", "########", ".######.", "..####..", "...##..." },
            new[] { "##....##", "###..###", "########", "########", "########", ".######.", "..####..", "........" },
            new[] { ".....##.", ".....###", ".....##.", "#...##..", "##.###..", "#######.", ".#####..", "..###..." }
        };

        public static bool Active(this ShapePreset shape, Vector2Int p) =>
            shape == ShapePreset.Rectangle || (uint)p.x < 16 && (uint)p.y < 16 && Rows[(int)shape][7 - p.y / 2][p.x / 2] == '#';

        public static int Cells(this ShapePreset shape, Vector2Int size) => shape == ShapePreset.Rectangle
            ? size.x * size.y : Rows[(int)shape].Sum(row => row.Count(c => c == '#')) * 4;

        public static bool UsesShape(this LevelData data) => data.editorFullShape || data.editorShape != ShapePreset.Rectangle;
    }
}
