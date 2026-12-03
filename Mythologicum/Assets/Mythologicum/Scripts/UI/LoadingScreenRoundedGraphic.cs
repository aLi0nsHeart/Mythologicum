using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Resolution-independent arches, capsule masks and thin trim for the loading screen.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LoadingScreenRoundedGraphic : MaskableGraphic
    {
        public float radius;
        public float outline;
        public bool roundBottom = true;
        private const int SegmentsPerCorner = 16;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            float r = Mathf.Clamp(radius, 0, Mathf.Min(rect.width, rect.height) * .5f);
            float stroke = Mathf.Clamp(outline, 0, Mathf.Min(rect.width, rect.height) * .5f);
            var inner = new Rect(rect.x + stroke, rect.y + stroke, Mathf.Max(0, rect.width - 2 * stroke),
                Mathf.Max(0, rect.height - 2 * stroke));
            int count = 4 * (SegmentsPerCorner + 1);
            if (stroke <= 0) mesh.AddVert(rect.center, color, Vector2.zero);
            for (int i = 0; i < count; i++)
            {
                mesh.AddVert(Point(rect, r, i), color, Vector2.zero);
                if (stroke > 0) mesh.AddVert(Point(inner, Mathf.Max(0, r - stroke), i), color, Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                if (stroke <= 0) mesh.AddTriangle(0, i + 1, next + 1);
                else
                {
                    mesh.AddTriangle(i * 2, next * 2, i * 2 + 1);
                    mesh.AddTriangle(next * 2, next * 2 + 1, i * 2 + 1);
                }
            }
        }

        private Vector2 Point(Rect rect, float r, int index)
        {
            int corner = index / (SegmentsPerCorner + 1);
            float angle = (corner * 90f + index % (SegmentsPerCorner + 1) * 90f / SegmentsPerCorner) * Mathf.Deg2Rad;
            float localRadius = !roundBottom && corner >= 2 ? 0 : r;
            var centre = new Vector2(corner == 0 || corner == 3 ? rect.xMax - localRadius : rect.xMin + localRadius,
                corner < 2 ? rect.yMax - localRadius : rect.yMin + localRadius);
            return centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * localRadius;
        }
    }
}
