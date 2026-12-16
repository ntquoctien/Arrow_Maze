using System;
using System.Linq;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    public static class LevelShape
    {
        // Research 10, top to bottom. Each pixel expands to a square of side 2, 3 or 4.
        private static readonly string[][] Rows =
        {
            Array.Empty<string>(),
            new[] { ".##..##.", "########", "########", "########", ".######.", "..####..", "...##...", "........" },
            new[] { "...##...", "..####..", ".######.", "########", "########", ".######.", "..####..", "...##..." },
            new[] { "##....##", "###..###", "########", "########", "########", ".######.", "..####..", "........" },
            new[] { ".....##.", ".....###", ".....##.", "#...##..", "##.###..", "#######.", ".#####..", "..###..." }
        };

        public static bool Supported(int width, int height) => width == height && width is 16 or 24 or 32;

        public static bool Active(this ShapePreset shape, Vector2Int p, int side = 16)
        {
            if (shape == ShapePreset.Rectangle) return true;
            if (!Supported(side, side) || (uint)p.x >= side || (uint)p.y >= side) return false;
            int scale = side / 8;
            return Rows[(int)shape][7 - p.y / scale][p.x / scale] == '#';
        }

        public static int Cells(this ShapePreset shape, Vector2Int size) => shape == ShapePreset.Rectangle
            ? size.x * size.y : Rows[(int)shape].Sum(row => row.Count(c => c == '#')) * (size.x / 8) * (size.x / 8);

        public static bool UsesShape(this LevelData data) => data.editorFullShape || data.editorShape != ShapePreset.Rectangle;
    }
}
