// Outlastaphobia - Megalophobia level: how tall the city is at any point, for the Sentinel.

using UnityEngine;

namespace Outlastaphobia.Megalophobia
{
    /// <summary>
    /// A grid of rooftop heights, filled in by the level builder from the buildings it generates. Each
    /// cell holds the height of the tallest building that touches it (0 = street or plaza), so a lookup
    /// never says "lower" than a roof that is really there. Outside the grid the ground is at 0.
    /// The Sentinel uses it to keep its head and hands on top of the city instead of inside it.
    /// No physics is involved, so it costs next to nothing on the headset.
    /// </summary>
    public class CityHeightField : MonoBehaviour
    {
        [Tooltip("World x and z of the corner of cell (0, 0).")]
        public Vector2 origin;
        public float cellSize = 10f;
        public int width;
        public int depth;
        [HideInInspector] public float[] heights;

        /// <summary>Height of the highest roof at (x, z), or 0.</summary>
        public float Sample(float x, float z)
        {
            if (heights == null || heights.Length != width * depth || cellSize <= 0f) return 0f;
            int i = Mathf.FloorToInt((x - origin.x) / cellSize);
            int j = Mathf.FloorToInt((z - origin.y) / cellSize);
            if (i < 0 || j < 0 || i >= width || j >= depth) return 0f;
            return heights[j * width + i];
        }

        /// <summary>Builder helper: sizes the grid and clears it.</summary>
        public void Allocate(Vector2 min, Vector2 max, float cell)
        {
            origin = min;
            cellSize = cell;
            width = Mathf.Max(1, Mathf.CeilToInt((max.x - min.x) / cell));
            depth = Mathf.Max(1, Mathf.CeilToInt((max.y - min.y) / cell));
            heights = new float[width * depth];
        }

        /// <summary>Builder helper: raises every cell the box's footprint touches to at least 'top'.</summary>
        public void AddBox(Vector2 centre, Vector2 halfSize, float top)
        {
            int i0 = Mathf.Max(0, Mathf.FloorToInt((centre.x - halfSize.x - origin.x) / cellSize));
            int i1 = Mathf.Min(width - 1, Mathf.FloorToInt((centre.x + halfSize.x - origin.x) / cellSize));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((centre.y - halfSize.y - origin.y) / cellSize));
            int j1 = Mathf.Min(depth - 1, Mathf.FloorToInt((centre.y + halfSize.y - origin.y) / cellSize));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    heights[j * width + i] = Mathf.Max(heights[j * width + i], top);
        }
    }
}
