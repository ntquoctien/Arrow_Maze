using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // Runtime tint colors. Kept out of LevelData so recoloring never touches level content.
    [CreateAssetMenu(menuName = "Arrow Maze/Arrow Palette")]
    public sealed class ArrowPaletteSO : ScriptableObject
    {
        public Color[] arrowColors = new Color[10];
        [Tooltip("Reserved for blocked feedback. Never assign it to an arrow.")]
        public Color blockedColor = Color.red;
    }
}
