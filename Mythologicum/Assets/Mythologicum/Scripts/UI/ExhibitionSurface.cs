using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Aspect-safe exhibition artwork. Resizing changes UVs, not the source texture or trim proportions.</summary>
    public sealed class ExhibitionSurface : MonoBehaviour
    {
        [field: SerializeField] public ExhibitionSkinDefinition Definition { get; private set; }
        [field: SerializeField] public RawImage Pattern { get; private set; }
        [field: SerializeField] public LoadingScreenRoundedGraphic Edge { get; private set; }
        [field: SerializeField] public bool Burgundy { get; private set; }
        [SerializeField] private RectTransform rectangle;
        private Vector2 lastSize;
        [SerializeField] private Sprite source;
        [SerializeField] private Rect crop;
        public static ExhibitionSurface Create(Transform parent, string name, Rect area, ExhibitionSkinDefinition definition,
            bool burgundy = false, bool blocksInput = true, float? radius = null)
        {
            var root = ManagementWidgets.Rect(parent, name, area.position, area.size);
            var view = root.gameObject.AddComponent<ExhibitionSurface>();
            view.Build(definition, burgundy, blocksInput, radius ?? definition.panelRadius); return view;
        }
        public static ExhibitionSurface Fill(RectTransform parent, string name, ExhibitionSkinDefinition definition,
            bool burgundy = false, bool blocksInput = false, float? radius = null, float inset = 0)
        {
            var surface = Create(parent, name, new Rect(Vector2.zero, parent.rect.size), definition, burgundy, blocksInput, radius);
            surface.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            Stretch((RectTransform)surface.transform, inset); surface.transform.SetAsFirstSibling(); surface.Refresh(); return surface;
        }
        private void Build(ExhibitionSkinDefinition definition, bool burgundy, bool blocksInput, float radius)
        {
            Definition = definition; Burgundy = burgundy; rectangle = (RectTransform)transform;
            var palette = definition.palette;
            var backing = Shape(rectangle, "Exhibition backing", palette.recess, radius); backing.raycastTarget = blocksInput;
            var mask = Shape(rectangle, "Exhibition pattern mask", Color.white, Mathf.Max(0, radius - .5f));
            Stretch(mask.rectTransform, .5f); mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            Pattern = ManagementWidgets.Rect(mask.transform, "Exhibition pattern", Vector2.zero, rectangle.rect.size).gameObject.AddComponent<RawImage>();
            Stretch(Pattern.rectTransform, 0); Pattern.raycastTarget = false;
            source = burgundy ? palette.burgundyPattern : palette.pattern;
            crop = burgundy ? palette.plaqueCrop : new Rect(0, 0, 1, 1);
            Pattern.texture = source != null ? source.texture : null; Pattern.color = burgundy ? Color.white : palette.teal;
            UIThemeElement.Mark(Pattern.gameObject, UIThemeRole.Ignore);
            Edge = Shape(rectangle, "Exhibition gold trim", palette.gold, radius); Edge.outline = definition.trim;
            Refresh();
        }
        private static LoadingScreenRoundedGraphic Shape(RectTransform parent, string name, Color color, float radius)
        {
            var shape = ManagementWidgets.Rect(parent, name, Vector2.zero, parent.rect.size).gameObject.AddComponent<LoadingScreenRoundedGraphic>();
            shape.gameObject.AddComponent<LayoutElement>().ignoreLayout=true;
            Stretch(shape.rectTransform, 0); shape.color = color; shape.radius = radius; shape.raycastTarget = false;
            UIThemeElement.Mark(shape.gameObject, UIThemeRole.Ignore); return shape;
        }
        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
        }
        public void UseBluePlaque()
        {
            source = Definition.palette.bluePattern; crop = Definition.palette.plaqueCrop;
            Pattern.texture = source != null ? source.texture : null; Pattern.color = Color.white;
            lastSize = new Vector2(-1, -1); Refresh();
        }
        public void Refresh()
        {
            if (rectangle == null || Pattern == null || source == null || lastSize == rectangle.rect.size) return;
            lastSize = rectangle.rect.size;
            var sprite = source.rect; var texture = source.texture;
            var area = new Rect((sprite.x + sprite.width * crop.x) / texture.width, (sprite.y + sprite.height * crop.y) / texture.height,
                sprite.width * crop.width / texture.width, sprite.height * crop.height / texture.height);
            float aspect = Mathf.Max(1, rectangle.rect.width) / Mathf.Max(1, rectangle.rect.height);
            float sourceAspect = texture.width * area.width / (texture.height * area.height);
            float width = area.width * Mathf.Min(1, aspect / sourceAspect), height = area.height * Mathf.Min(1, sourceAspect / aspect);
            Pattern.uvRect = new Rect(area.x + (area.width - width) * .5f, area.y + (area.height - height) * .5f, width, height);
        }
        private void OnRectTransformDimensionsChange() => Refresh();
    }
}
