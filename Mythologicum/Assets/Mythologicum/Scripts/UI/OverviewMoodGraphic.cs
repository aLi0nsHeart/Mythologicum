using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Small expression badges, distinguishable by mouth and brow shape as well as colour.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class OverviewMoodGraphic : MaskableGraphic
    {
        private OverviewMood mood;
        private static readonly Color32 Ink = new Color32(27, 24, 21, 255);
        private static readonly Color32[] Colours = {
            new Color32(255, 213, 122, 255), new Color32(124, 234, 162, 255),
            new Color32(255, 162, 87, 255), new Color32(255, 109, 88, 255), new Color32(187, 176, 255, 255)
        };

        public void Show(OverviewMood value)
        {
            if (mood == value) return;
            mood = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            float scale = rect.width / 26;
            Disk(0, 0, 13, Ink, 20);
            Disk(0, 0, 11, Colours[(int)mood], 20);
            Disk(-4, 2.5f, 1.6f, Ink, 8);
            Disk(4, 2.5f, 1.6f, Ink, 8);
            if (mood == OverviewMood.Scared) Disk(0, -4.5f, 3, Ink, 10);
            else
            {
                if (mood == OverviewMood.Agitated)
                {
                    Stroke(-7, 6, -2, 3);
                    Stroke(7, 6, 2, 3);
                }
                float bend = mood == OverviewMood.Happy ? 3 : mood == OverviewMood.Calm ? 0 : -2.5f;
                Stroke(-5, -4 + bend * .5f, -1.5f, -4 - bend * .5f);
                Stroke(-2, -4 - bend * .5f, 2, -4 - bend * .5f);
                Stroke(1.5f, -4 - bend * .5f, 5, -4 + bend * .5f);
            }

            void Disk(float x, float y, float radius, Color32 colour, int segments)
            {
                int start = mesh.currentVertCount;
                var centre = rect.center + new Vector2(x, y) * scale;
                for (int i = 0; i < segments; i++)
                {
                    float angle = i * (2 * Mathf.PI / segments);
                    var v = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    mesh.AddVert(centre + v * (radius * scale), colour, Vector2.zero);
                    if (i > 1) mesh.AddTriangle(start, start + i - 1, start + i);
                }
            }

            void Stroke(float x, float y, float x2, float y2)
            {
                int start = mesh.currentVertCount;
                Vector2 a = rect.center + new Vector2(x, y) * scale;
                Vector2 b = rect.center + new Vector2(x2, y2) * scale;
                Vector2 n = Vector2.Perpendicular(b - a).normalized * (1.1f * scale);
                mesh.AddVert(a - n, Ink, Vector2.zero); mesh.AddVert(a + n, Ink, Vector2.zero);
                mesh.AddVert(b + n, Ink, Vector2.zero); mesh.AddVert(b - n, Ink, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }
}
