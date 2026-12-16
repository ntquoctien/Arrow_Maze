using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // Shared by Level Studio and gameplay.
    [CreateAssetMenu(menuName = "Arrow Maze/Arrow Palette")]
    public sealed class ArrowPaletteSO : ScriptableObject
    {
        public Color[] arrowColors = new Color[10];
        [Tooltip("Reserved for blocked feedback. Never assign it to an arrow.")]
        public Color blockedColor = Color.red;

        public Color Resolve(int index, Color saved)
        {
            // Legacy imports and generated arrows may carry colors outside this palette.
            return System.Array.IndexOf(arrowColors, saved) >= 0 ? saved : arrowColors[index % arrowColors.Length];
        }
    }
}
