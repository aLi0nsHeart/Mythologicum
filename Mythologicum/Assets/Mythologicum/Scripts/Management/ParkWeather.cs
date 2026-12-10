using System;
using System.Collections.Generic;
using System.IO;

namespace Mythologicum
{
    public enum WeatherKind { Sunny, Rainy, Dry, Foggy }

    [Serializable]
    public sealed class WeatherEffects
    {
        [UnityEngine.Min(0), UnityEngine.Tooltip("Relative chance when this type is eligible. Consecutive weather periods differ.")]
        public float weight = 1;
        [UnityEngine.Range(0, 10)] public float thirstMultiplier = 1;
        [UnityEngine.Range(0, 1)] public float sightMultiplier = 1;
        [UnityEngine.Range(0, 10)] public float exhaustionMultiplier = 1;
        internal float Weight => float.IsNaN(weight) || float.IsInfinity(weight) ? 0 : Math.Max(0, weight);
        internal static float Factor(float value, float fallback = 1) => float.IsNaN(value) || float.IsInfinity(value)
            ? fallback : Math.Max(0, Math.Min(10, value));
    }

    [Serializable]
    public sealed class WeatherRules
    {
        [UnityEngine.Min(1), UnityEngine.Tooltip("Simulation seconds per period, up to 86400. 600 = ten minutes.")]
        public float intervalSeconds = 600;
        [UnityEngine.Range(1, 8)] public int forecastCount = 3;
        public WeatherKind startingWeather = WeatherKind.Sunny;
        public WeatherEffects sunny = new WeatherEffects();
        public WeatherEffects rainy = new WeatherEffects { exhaustionMultiplier = 1.5f };
        public WeatherEffects dry = new WeatherEffects { thirstMultiplier = 1.75f };
        public WeatherEffects foggy = new WeatherEffects { sightMultiplier = .55f };
        public float Interval => float.IsNaN(intervalSeconds) || float.IsInfinity(intervalSeconds)
            ? 600 : Math.Max(1, Math.Min(86400, intervalSeconds));
        public int ForecastCount => Math.Max(1, Math.Min(8, forecastCount));
        public WeatherEffects For(WeatherKind kind) => kind == WeatherKind.Rainy ? rainy : kind == WeatherKind.Dry ? dry
            : kind == WeatherKind.Foggy ? foggy : sunny;
    }

    [Serializable]
    public sealed class WeatherSave
    {
        public WeatherKind current;
        public float remaining;
        public int randomState;
        public List<WeatherKind> forecast;
    }

    /// <summary>One simulation clock and pre-rolled forecast for the whole park. No Unity random state or per-tick allocations.</summary>
    public sealed class ParkWeather
    {
        public WeatherRules Rules { get; }
        public WeatherKind Current { get; private set; }
        public double Remaining { get; private set; }
        public IReadOnlyList<WeatherKind> Forecast => forecast;
        public float ThirstMultiplier => WeatherEffects.Factor(Rules.For(Current)?.thirstMultiplier ?? 1);
        // Perception broad-phase searches use the species' full range; weather can shorten, never extend it.
        public float SightMultiplier => Math.Min(1, WeatherEffects.Factor(Rules.For(Current)?.sightMultiplier ?? 1));
        public float ExhaustionMultiplier => WeatherEffects.Factor(Rules.For(Current)?.exhaustionMultiplier ?? 1);
        private readonly List<WeatherKind> forecast = new List<WeatherKind>();
        private uint random;
        public ParkWeather(WeatherRules rules = null, int seed = 1)
        {
            Rules = rules ?? new WeatherRules();
            random = unchecked((uint)seed) ^ 0x9E3779B9u;
            if (random == 0) random = 1;
            Current = Valid(Rules.startingWeather) ? Rules.startingWeather : WeatherKind.Sunny;
            Remaining = Rules.Interval;
            FillForecast();
        }
        public void Tick(float seconds)
        {
            // Unity frame deltas are bounded. Reject corrupt deltas rather than looping on infinity or years of elapsed time.
            if (seconds <= 0 || seconds > 86400 || float.IsNaN(seconds)) return;
            Remaining -= seconds;
            while (Remaining <= 0)
            {
                Current = forecast[0]; forecast.RemoveAt(0);
                Remaining += Rules.Interval;
                FillForecast();
            }
        }
        private void FillForecast()
        {
            while (forecast.Count < Rules.ForecastCount)
                forecast.Add(Choose(forecast.Count > 0 ? forecast[forecast.Count - 1] : Current));
        }
        private WeatherKind Choose(WeatherKind previous)
        {
            random ^= random << 13; random ^= random >> 17; random ^= random << 5;
            double total = 0;
            for (int i = 0; i < 4; i++) if (i != (int)previous) total += Rules.For((WeatherKind)i)?.Weight ?? 0;
            if (total <= 0) return (WeatherKind)(((int)previous + 1 + random % 3) % 4);
            double pick = (random / 4294967296d) * total;
            for (int i = 0; i < 4; i++)
                if (i != (int)previous)
                {
                    pick -= Rules.For((WeatherKind)i)?.Weight ?? 0;
                    if (pick < 0) return (WeatherKind)i;
                }
            return (WeatherKind)(((int)previous + 1) % 4);
        }
        public WeatherSave Capture() => new WeatherSave { current = Current, remaining = (float)Remaining,
            randomState = unchecked((int)random), forecast = new List<WeatherKind>(forecast) };
        public static void Validate(WeatherSave saved)
        {
            if (saved == null || !Valid(saved.current) || saved.randomState == 0 || float.IsNaN(saved.remaining)
                || float.IsInfinity(saved.remaining) || saved.remaining <= 0 || saved.remaining > 86400
                || saved.forecast == null || saved.forecast.Count < 1 || saved.forecast.Count > 8)
                throw new InvalidDataException(Loc.Text("weather.save.invalid"));
            foreach (var kind in saved.forecast) if (!Valid(kind)) throw new InvalidDataException(Loc.Text("weather.save.invalid"));
        }
        public void Restore(WeatherSave saved)
        {
            Validate(saved);
            Current = saved.current; Remaining = saved.remaining; random = unchecked((uint)saved.randomState);
            forecast.Clear(); forecast.AddRange(saved.forecast);
            // Preserve all already-announced weather even if the designer has reduced the forecast length.
            FillForecast();
        }
        public static bool Valid(WeatherKind kind) => kind >= WeatherKind.Sunny && kind <= WeatherKind.Foggy;
        public static string NameId(WeatherKind kind) => kind == WeatherKind.Rainy ? "weather.rainy" : kind == WeatherKind.Dry ? "weather.dry"
            : kind == WeatherKind.Foggy ? "weather.foggy" : "weather.sunny";
    }
}
