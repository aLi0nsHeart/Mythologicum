using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>One shared weather sprite selection for the HUD, forecasts and handbook. Keeps designer sprite overrides.</summary>
    public sealed class WeatherIconView : MonoBehaviour
    {
        public WeatherKind Kind { get; private set; }
        public Image Artwork { get; private set; }
        private WeatherDefinition definition;
        private WeatherIconGraphic fallback;
        public static WeatherIconView Create(Transform parent, string name, Rect area, Color tint, WeatherKind kind)
        {
            var root = ManagementWidgets.Rect(parent, name, area.position, area.size);
            var icon = root.gameObject.AddComponent<WeatherIconView>();
            icon.definition = WeatherDefinition.Current;
            icon.Artwork = ManagementWidgets.Rect(root, "Weather artwork", Vector2.zero, area.size).gameObject.AddComponent<Image>();
            icon.Artwork.preserveAspect = true; icon.Artwork.color = tint; icon.Artwork.raycastTarget = false;
            UIThemeElement.Mark(icon.Artwork.gameObject, UIThemeRole.Ignore);
            icon.fallback = ManagementWidgets.Rect(root, "Weather fallback", Vector2.zero, area.size).gameObject.AddComponent<WeatherIconGraphic>();
            icon.fallback.color = tint; icon.fallback.raycastTarget = false;
            UIThemeElement.Mark(icon.fallback.gameObject, UIThemeRole.Ignore);
            icon.Set(kind); return icon;
        }
        public void Set(WeatherKind kind)
        {
            Kind = kind;
            var sprite = definition != null ? definition.Icon(kind) : null;
            Artwork.sprite = sprite; Artwork.gameObject.SetActive(sprite != null);
            fallback.gameObject.SetActive(sprite == null); fallback.Kind = kind;
        }
    }
}
