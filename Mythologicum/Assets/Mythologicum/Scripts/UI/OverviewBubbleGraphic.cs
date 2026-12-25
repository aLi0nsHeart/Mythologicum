using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>A small clipped-corner frame with a pointer that stays over its subject when the label shifts.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OverviewBubbleGraphic : MaskableGraphic
    {
        private Vector2 tip;
        private static readonly Color32 Shadow = new Color32(16, 10, 7, 185);
        private static readonly Color32 Gold = new Color32(236, 190, 96, 255);
        private static readonly Color32 Teal = new Color32(14, 53, 54, 250);
        private static readonly Color32 Deep = new Color32(10, 35, 38, 250);

        public void PointTo(Vector2 point)
        {
            if ((tip - point).sqrMagnitude < .04f) return;
            tip = point;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float width = rectTransform.rect.width, height = rectTransform.rect.height;
            if (tip.y < 0 || tip.y > height)
            {
                float x = Mathf.Clamp(tip.x, 16, width - 16);
                float edge = tip.y < 0 ? 1 : height - 1;
                var end = new Vector2(x, Mathf.Clamp(tip.y, -16, height + 16));
                if (tip != end)
                {
                    Vector2 normal = Vector2.Perpendicular(tip - end).normalized;
                    Quad(end - normal, tip - normal, tip + normal, end + normal, Gold);
                }
                Quad(new Vector2(x - 10, edge), end - Vector2.right, end + Vector2.right, new Vector2(x + 10, edge), Gold);
            }
            Panel(-1, -3, width + 1, height, 9, Shadow, Shadow);
            Panel(0, 0, width, height, 8, Gold, Gold);
            Panel(1.6f, 1.6f, width - 1.6f, height - 1.6f, 7, Deep, Teal);
            Panel(5, 5, 51, 51, 4, new Color32(31, 14, 19, 255), new Color32(104, 40, 35, 255));

            void Panel(float l, float b, float r, float t, float cut, Color32 bottom, Color32 top)
            {
                int start = mesh.currentVertCount;
                Point(l + cut, b, bottom); Point(l, b + cut, bottom);
                Point(l, t - cut, top); Point(l + cut, t, top);
                Point(r - cut, t, top); Point(r, t - cut, top);
                Point(r, b + cut, bottom); Point(r - cut, b, bottom);
                for (int i = 1; i < 7; i++) mesh.AddTriangle(start, start + i, start + i + 1);
            }
            void Point(float x, float y, Color32 colour) => mesh.AddVert(new Vector2(x, y), colour, Vector2.zero);
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 colour)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(a, colour, Vector2.zero); mesh.AddVert(b, colour, Vector2.zero);
                mesh.AddVert(c, colour, Vector2.zero); mesh.AddVert(d, colour, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
