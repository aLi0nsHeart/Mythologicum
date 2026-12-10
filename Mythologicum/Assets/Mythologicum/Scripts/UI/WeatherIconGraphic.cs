using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>Crisp small weather symbols; a designer-assigned sprite can replace any symbol in WeatherDefinition.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WeatherIconGraphic : MaskableGraphic
    {
        private WeatherKind kind;
        public WeatherKind Kind { get => kind; set { if (kind == value) return; kind = value; SetVerticesDirty(); } }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (kind == WeatherKind.Sunny || kind == WeatherKind.Dry)
            {
                Disk(mesh, .5f, .52f, .18f);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI / 4;
                    var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Line(mesh, new Vector2(.5f, .52f) + direction * .27f, new Vector2(.5f, .52f) + direction * .42f, .06f);
                }
                if (kind == WeatherKind.Dry)
                {
                    Line(mesh, new Vector2(.12f, .08f), new Vector2(.28f, .02f), .045f);
                    Line(mesh, new Vector2(.28f, .02f), new Vector2(.48f, .1f), .045f);
                    Line(mesh, new Vector2(.48f, .1f), new Vector2(.7f, .02f), .045f);
                    Line(mesh, new Vector2(.7f, .02f), new Vector2(.88f, .08f), .045f);
                }
                return;
            }
            Disk(mesh, .3f, .65f, .17f); Disk(mesh, .5f, .75f, .2f); Disk(mesh, .72f, .65f, .18f);
            Line(mesh, new Vector2(.28f, .53f), new Vector2(.75f, .53f), .16f);
            if (kind == WeatherKind.Rainy)
                for (int i = 0; i < 3; i++) Line(mesh, new Vector2(.3f + i * .23f, .33f), new Vector2(.22f + i * .23f, .12f), .06f);
            else
            {
                Line(mesh, new Vector2(.12f, .33f), new Vector2(.86f, .33f), .05f);
                Line(mesh, new Vector2(.22f, .19f), new Vector2(.75f, .19f), .05f);
                Line(mesh, new Vector2(.1f, .05f), new Vector2(.83f, .05f), .05f);
            }
        }
        private Vector2 Point(Vector2 p) => new Vector2(rectTransform.rect.xMin + p.x * rectTransform.rect.width,
            rectTransform.rect.yMin + p.y * rectTransform.rect.height);
        private void Disk(VertexHelper mesh, float x, float y, float radius)
        {
            int start = mesh.currentVertCount; mesh.AddVert(Point(new Vector2(x, y)), color, Vector2.zero);
            const int segments = 20;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                mesh.AddVert(Point(new Vector2(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius)), color, Vector2.zero);
            }
            for (int i = 0; i < segments; i++) mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % segments);
        }
        private void Line(VertexHelper mesh, Vector2 from, Vector2 to, float thickness)
        {
            var difference = to - from; var offset = new Vector2(-difference.y, difference.x).normalized * thickness * .5f;
            int start = mesh.currentVertCount;
            mesh.AddVert(Point(from - offset), color, Vector2.zero); mesh.AddVert(Point(from + offset), color, Vector2.zero);
            mesh.AddVert(Point(to + offset), color, Vector2.zero); mesh.AddVert(Point(to - offset), color, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
