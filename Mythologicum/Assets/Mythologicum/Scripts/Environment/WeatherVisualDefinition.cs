using DynamicWeatherSystem;
using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/Weather visuals", fileName = "WeatherVisuals")]
    public sealed class WeatherVisualDefinition : ScriptableObject
    {
        [Header("Imported weather modules and runtime sky material")]
        public GameObject rig;
        public Material skyMaterial;
        [Header("Weather appearances: lighting, haze and precipitation")]
        public WeatherStateData sunny, rainy, dry, foggy;
        [Header("Smooth changes, in simulation seconds")]
        [Min(0)] public float transitionSeconds = 12;
        [Header("Sun elevation offsets from the scene's authored sunlight, in degrees")]
        public float sunnyElevationOffset, rainyElevationOffset, dryElevationOffset = -20, foggyElevationOffset;
        [Header("Rain visibility and budget")]
        [Range(0, 2)] public float rainDensity = .8f;
        public Vector2 rainDropWidth = new Vector2(.035f, .065f);
        [Range(0, .05f)] public float minimumRainScreenSize = .0007f;
        [Range(.001f, .1f)] public float maximumRainScreenSize = .02f;
        public WeatherStateData State(WeatherKind kind) => kind == WeatherKind.Rainy ? rainy : kind == WeatherKind.Dry ? dry : kind == WeatherKind.Foggy ? foggy : sunny;
        public int Index(WeatherStateData state) => state == rainy ? 1 : state == dry ? 2 : state == foggy ? 3 : 0;
        public float Elevation(int index) => index == 1 ? rainyElevationOffset : index == 2 ? dryElevationOffset : index == 3 ? foggyElevationOffset : sunnyElevationOffset;
        public static WeatherVisualDefinition Current => Resources.Load<WeatherVisualDefinition>("Weather/WeatherVisuals");
    }
}
