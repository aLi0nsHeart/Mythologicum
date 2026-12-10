using System;
using System.IO;
using System.Linq;
using Mythologicum;

public static class WeatherChecks
{
    private static int checks;
    private static void Check(bool yes, string why) { checks++; if (!yes) throw new Exception(why); }
    private static void Near(double expected, double actual, string why) => Check(Math.Abs(expected - actual) < .001, why + ": " + actual);
    private static void Reject(Action action, string why)
    { bool rejected = false; try { action(); } catch (InvalidDataException) { rejected = true; } Check(rejected, why); }
    public static void Main()
    {
        var weather = new ParkWeather(seed: 34871);
        Near(600, weather.Remaining, "Ten simulation minutes by default");
        Check(weather.Current == WeatherKind.Sunny && weather.Forecast.Count == 3, "Neutral starting weather and three announced periods");
        Near(1, weather.ThirstMultiplier, "Sunny neutral hydration"); Near(1, weather.ExhaustionMultiplier, "Sunny neutral energy");
        var next = weather.Forecast[0]; weather.Tick(599.75f);
        Check(weather.Current == WeatherKind.Sunny, "No premature change"); Near(.25, weather.Remaining, "Fractional time preserved");
        weather.Tick(0); weather.Tick(-1); weather.Tick(float.NaN); weather.Tick(float.PositiveInfinity);
        Near(.25, weather.Remaining, "Pause and corrupt deltas cannot alter the clock");
        weather.Tick(.25f); Check(weather.Current == next, "Forecast happens at the exact boundary"); Near(600, weather.Remaining, "New period receives full duration");
        var checkpoint = weather.Capture(); var resumed = new ParkWeather(seed: 999); resumed.Restore(checkpoint);
        checkpoint.forecast[0] = WeatherKind.Sunny;
        for (int i = 0; i < 500; i++)
        {
            float delta = 1 + (i % 7) * 137.75f;
            weather.Tick(delta); resumed.Tick(delta);
            Check(weather.Current == resumed.Current && weather.Forecast.SequenceEqual(resumed.Forecast), "Save preserves all future random choices");
            Near(weather.Remaining, resumed.Remaining, "Save preserves the countdown");
            var previous = weather.Current;
            foreach (var period in weather.Forecast) { Check(period != previous, "Consecutive periods visibly change weather"); previous = period; }
        }
        var rules = new WeatherRules { intervalSeconds = 10 };
        rules.sunny.weight = rules.dry.weight = rules.foggy.weight = 0; rules.rainy.weight = 1;
        var rainy = new ParkWeather(rules); Check(rainy.Forecast[0] == WeatherKind.Rainy, "Editable weights choose the next eligible type");
        rainy.Tick(10); Near(1.5, rainy.ExhaustionMultiplier, "Rain increases fatigue");
        var saved = rainy.Capture(); saved.current = WeatherKind.Dry; rainy.Restore(saved); Near(1.75, rainy.ThirstMultiplier, "Dry raises thirst");
        saved.current = WeatherKind.Foggy; rainy.Restore(saved); Near(.55, rainy.SightMultiplier, "Fog reduces sight");
        var vitals = new CreatureVitals(0, 0); var hydration = new CreatureThirstSettings { thirstPerSecond = 1 };
        vitals.TickThirst(10 * rainy.ThirstMultiplier, hydration); Near(10, vitals.Thirst, "Fog does not accidentally change hydration");
        saved.current = WeatherKind.Dry; rainy.Restore(saved); vitals.TickThirst(10 * rainy.ThirstMultiplier, hydration);
        Near(27.5, vitals.Thirst, "Dry thirst scaling composes with existing species needs");
        Near(27.5, vitals.Drink(70), "Refreshments can satisfy thirst"); Near(0, vitals.Thirst, "Hydration cannot exceed full");
        var rested = new CreatureEnergy(20); rested.Tick(10, 1 * rainy.ExhaustionMultiplier, 1, true, 3);
        Near(50, rested.Energy, "Weather never multiplies rest recovery");
        var neutralMood = new VisitorMood(); var thirstyMood = new VisitorMood();
        neutralMood.Tick(10, 0, 100, 0, false, false, 30, 300);
        thirstyMood.Tick(10, 0, 100, 0, false, false, 30, 300, thirst: 100);
        Check(thirstyMood.Satisfaction < neutralMood.Satisfaction, "Unsatisfied visitor thirst affects mood");
        Reject(() => rainy.Restore(null), "Missing weather payload rejected");
        saved = rainy.Capture(); saved.remaining = float.NaN; Reject(() => rainy.Restore(saved), "Non-finite countdown rejected");
        saved = rainy.Capture(); saved.forecast.Clear(); Reject(() => rainy.Restore(saved), "Empty schedule rejected");
        saved = rainy.Capture(); saved.forecast[0] = (WeatherKind)99; Reject(() => rainy.Restore(saved), "Unknown weather rejected");
        saved = rainy.Capture(); saved.randomState = 0; Reject(() => rainy.Restore(saved), "Invalid random state rejected");
        Check(Loc.Text("weather.guide.article").Contains("REFRESHMENTS", StringComparison.OrdinalIgnoreCase), "English encyclopedia explains kiosk refreshments");
        Check(System.Text.RegularExpressions.Regex.Matches(WeatherReport.Summary(weather), @"\b\d+:\d{2}\b").Count == 1
            && System.Text.RegularExpressions.Regex.Matches(WeatherReport.Detail(weather), @"\b\d+:\d{2}\b").Count == 0,
            "Only the next change has a countdown; future weather is shown without timers");
        Console.WriteLine("PASS: " + checks + " weather timing, forecast, effects, mood and save checks.");
    }
}
