using UnityEngine;

namespace ArrowMaze.Foundation
{
    // One arrow of the Home spiral. It slides along its own path, like the arrows on the board.
    [ExecuteAlways]
    public sealed class HomeArrow : MonoBehaviour
    {
        [Tooltip("Corners of the path in cells, tail first. Every step is horizontal or vertical.")]
        [SerializeField] private Vector2[] points;
        [SerializeField, Min(1)] private float cellSize = 84, thickness = 36, headSize = 100;
        [Tooltip("How far the tail travels past the starting head, in canvas units.")]
        [SerializeField, Min(0)] private float exitDistance = 700;
        [Tooltip("One per path step, so one fewer than the points.")]
        [SerializeField] private RectTransform[] segments;
        [SerializeField] private RectTransform head;

        public float ExitTravel
        {
            get
            {
                float length = exitDistance;
                for (int i = 1; i < points.Length; i++) length += Step(i).magnitude;
                return length;
            }
        }

        private Vector2 Step(int i) => (points[i] - points[i - 1]) * cellSize;

        private void OnEnable()
        {
            if (IsReady) Show(0);
        }

        // Keeps the Scene view in step with Inspector edits.
        private void Update()
        {
            if (!Application.isPlaying && IsReady) Show(0);
        }

        private bool IsReady => head && points != null && segments != null && points.Length > 1
            && segments.Length == points.Length - 1 && System.Array.TrueForAll(segments, s => s);

        public void Show(float travel)
        {
            float tail = travel, tip = travel + ExitTravel - exitDistance;
            for (int i = 0; i < segments.Length; i++)
            {
                Vector2 step = Step(i + 1), forward = step.normalized;
                // The last step runs on past the head.
                float length = i == segments.Length - 1 ? float.MaxValue : step.magnitude;
                float from = Mathf.Max(tail, 0), to = Mathf.Min(tip, length);
                bool visible = to >= from;
                var size = Vector2.one * thickness;
                if (visible) size += new Vector2(Mathf.Abs(forward.x), Mathf.Abs(forward.y)) * (to - from);
                segments[i].sizeDelta = visible ? size : Vector2.zero;
                segments[i].anchoredPosition = points[i] * cellSize + forward * ((from + to) / 2);
                if (tip >= 0 && tip <= length)
                {
                    head.anchoredPosition = points[i] * cellSize + forward * tip;
                    head.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(forward.y, forward.x) * Mathf.Rad2Deg);
                }
                tail -= length;
                tip -= length;
            }
            head.sizeDelta = Vector2.one * headSize;
        }
    }
}
