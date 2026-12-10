using UnityEngine;

namespace Mythologicum
{
    [CreateAssetMenu(menuName = "Mythologicum/Weather", fileName = "DefaultWeather")]
    public sealed class WeatherDefinition : ScriptableObject
    {
        [Tooltip("Simulation seconds per weather period, forecast length, random weights and need/perception multipliers. 1 = unchanged.")]
        public WeatherRules rules = new WeatherRules();
        [Header("HUD icons: sunny, rainy, dry, foggy")]
        public Sprite sunny, rainy, dry, foggy;
        public Sprite Icon(WeatherKind kind) => kind == WeatherKind.Rainy ? rainy : kind == WeatherKind.Dry ? dry
            : kind == WeatherKind.Foggy ? foggy : sunny;
        public static WeatherDefinition Current => Resources.Load<WeatherDefinition>("Management/DefaultWeather");
    }
}
