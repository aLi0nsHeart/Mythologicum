using System;
using System.Text;

namespace Mythologicum
{
    public static class WeatherReport
    {
        public static string Countdown(double seconds)
        {
            int whole = (int)Math.Ceiling(Math.Max(0, seconds));
            return (whole / 60).ToString("00", Loc.Culture) + ":" + (whole % 60).ToString("00", Loc.Culture);
        }
        public static string Summary(ParkWeather weather) => Loc.Format("weather.report.current",
            Loc.Text(ParkWeather.NameId(weather.Current)), Countdown(weather.Remaining));
        public static string Detail(ParkWeather weather)
        {
            var text = new StringBuilder(Loc.Text("weather.report.forecast"));
            for (int i = 0; i < weather.Forecast.Count; i++)
                text.Append('\n').Append(Loc.Text(ParkWeather.NameId(weather.Forecast[i])));
            text.Append("\n\n").Append(Effects(weather));
            text.Append("\n\n").Append(Loc.Text("weather.report.care"));
            return text.ToString();
        }
        public static string Effects(ParkWeather weather) => Loc.Format("weather.report.effects", weather.ThirstMultiplier,
            weather.SightMultiplier * 100, weather.ExhaustionMultiplier);
    }
}
