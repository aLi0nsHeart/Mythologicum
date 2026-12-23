using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Current conditions and ordered forecast in the shared park-report design.</summary>
    public sealed class WeatherReportPresentation
    {
        public ScrollRect Scroll => article.Scroll;
        public Text Summary { get; }
        public WeatherIconView CurrentIcon { get; }
        public IReadOnlyList<WeatherIconView> ForecastIcons => icons;
        private readonly DatabaseScreen view;
        private readonly DatabaseArticlePresentation article;
        private readonly Text upcoming, effectsHeading, careHeading, care;
        private readonly DatabaseArticlePresentation.Metrics effects;
        private readonly RectTransform forecast;
        private readonly List<WeatherIconView> icons = new List<WeatherIconView>();
        private readonly List<Text> names = new List<Text>();
        private float forecastHeight;
        public WeatherReportPresentation(DatabaseScreen view)
        {
            this.view = view;
            article = new DatabaseArticlePresentation(view, "Weather report", view.Definition.managementArticleRect);
            article.Heading("Current weather heading", "ui.weather.article.current");
            var current = article.Custom("Current conditions symbol area", width => {
                ((RectTransform)CurrentIcon.transform).anchoredPosition = new Vector2((width - 64) * .5f, 0); return 64; });
            CurrentIcon = WeatherIconView.Create(current, "Current weather icon", new Rect(0, 0, 64, 64), view.Definition.gold, WeatherKind.Sunny);
            Summary = article.Paragraph("Current weather and next change", null, true);
            upcoming = article.Heading("Forecast heading", "weather.report.forecast");
            forecast = article.Custom("Upcoming weather icons", width => forecastHeight);
            effectsHeading = article.Heading("Weather effects heading", "ui.weather.article.effects");
            effects = article.Card("Current weather effects", 3, "ui.weather.metric.thirst", "ui.weather.metric.sight", "ui.weather.metric.exhaustion");
            careHeading = article.Heading("Weather care heading", "ui.weather.article.care");
            care = article.Paragraph("Weather care advice", "weather.report.care");
            SetVisible(false);
        }
        public void SetVisible(bool visible) => article.SetVisible(visible);
        public void Refresh(ParkWeather weather, bool reset)
        {
            CurrentIcon.Set(weather.Current); Summary.text = WeatherReport.Summary(weather);
            Loc.Set(upcoming, "weather.report.forecast"); Loc.Set(effectsHeading, "ui.weather.article.effects"); Loc.Set(careHeading, "ui.weather.article.care");
            int columns = Mathf.Max(1, Mathf.Min(4, weather.Forecast.Count)), rows = (weather.Forecast.Count + columns - 1) / columns;
            float width = Scroll.viewport.rect.width, cellWidth = width / columns, rowHeight = 126;
            if (icons.Count != weather.Forecast.Count)
            {
                ManagementWidgets.Clear(forecast); icons.Clear(); names.Clear();
                for (int i = 0; i < weather.Forecast.Count; i++)
                {
                    icons.Add(WeatherIconView.Create(forecast, "Forecast weather " + i, new Rect(0, 0, 56, 56), view.Definition.gold, weather.Forecast[i]));
                    var name = view.Label(forecast, "Forecast weather name " + i, new Rect(0, 0, cellWidth - 8, 48), view.Definition.smallSize);
                    name.alignment = TextAnchor.UpperCenter; names.Add(name);
                }
            }
            for (int i = 0; i < icons.Count; i++)
            {
                float x = i % columns * cellWidth, y = i / columns * rowHeight;
                icons[i].Set(weather.Forecast[i]); ((RectTransform)icons[i].transform).anchoredPosition = new Vector2(x + (cellWidth - 56) * .5f, -y);
                names[i].rectTransform.anchoredPosition = new Vector2(x + 4, -(y + 66)); names[i].rectTransform.sizeDelta = new Vector2(cellWidth - 8, 48);
                Loc.Set(names[i], ParkWeather.NameId(weather.Forecast[i]));
            }
            forecastHeight = rows * rowHeight;
            effects.Values[0].text = Loc.Format("ui.weather.value.multiplier", weather.ThirstMultiplier);
            effects.Values[1].text = Loc.Format("ui.park.value.percent", weather.SightMultiplier * 100);
            effects.Values[2].text = Loc.Format("ui.weather.value.multiplier", weather.ExhaustionMultiplier);
            Loc.Set(care, "weather.report.care"); article.Refresh(reset);
        }
    }
}
