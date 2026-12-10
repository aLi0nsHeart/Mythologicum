using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    /// <summary>A single next-change countdown, followed by ordered weather icons without duplicate timers.</summary>
    public sealed class WeatherReportPresentation
    {
        public ScrollRect Scroll { get; }
        public Text Summary { get; }
        public WeatherIconView CurrentIcon { get; }
        public IReadOnlyList<WeatherIconView> ForecastIcons => icons;
        private readonly DatabaseScreen view;
        private readonly Text upcoming, effects, care;
        private readonly RectTransform forecast;
        private readonly List<WeatherIconView> icons = new List<WeatherIconView>();
        private readonly List<Text> names = new List<Text>();
        public WeatherReportPresentation(DatabaseScreen view)
        {
            this.view = view;
            Scroll = view.CreateScrollArea(view.Content, "Weather report", new Rect(12, 90, 606, 718));
            var content = Scroll.content;
            CurrentIcon = WeatherIconView.Create(content, "Current weather icon", new Rect(8, 8, 72, 72), view.Definition.gold, WeatherKind.Sunny);
            Summary = view.Label(content, "Current weather and next change", new Rect(104, 0, 462, 96));
            Summary.alignment = TextAnchor.MiddleLeft;
            upcoming = view.Label(content, "Forecast heading", new Rect(0, 118, 576, 54), view.Definition.headingSize);
            forecast = ManagementWidgets.Rect(content, "Upcoming weather icons", new Vector2(0, 186), new Vector2(576, 120));
            effects = view.Label(content, "Current weather effects", new Rect(0, 320, 576, 160));
            care = view.Label(content, "Weather care advice", new Rect(0, 510, 576, 160), view.Definition.smallSize);
            SetVisible(false);
        }
        public void SetVisible(bool visible) => Scroll.gameObject.SetActive(visible);
        public void Refresh(ParkWeather weather, bool reset)
        {
            CurrentIcon.Set(weather.Current); Summary.text = WeatherReport.Summary(weather);
            Summary.font = LocalizationFonts.For(view.Definition.font, Summary.text);
            Loc.Set(upcoming, "weather.report.forecast");
            int columns = Mathf.Min(4, weather.Forecast.Count), rows = (weather.Forecast.Count + columns - 1) / columns;
            float width = Scroll.viewport.rect.width, cellWidth = width / columns, rowHeight = 126;
            if (icons.Count != weather.Forecast.Count)
            {
                ManagementWidgets.Clear(forecast); icons.Clear(); names.Clear();
                for (int i = 0; i < weather.Forecast.Count; i++)
                {
                    float x = i % columns * cellWidth, y = i / columns * rowHeight;
                    icons.Add(WeatherIconView.Create(forecast, "Forecast weather " + i,
                        new Rect(x + (cellWidth - 56) * .5f, y, 56, 56), view.Definition.gold, weather.Forecast[i]));
                    var name = view.Label(forecast, "Forecast weather name " + i, new Rect(x + 4, y + 66, cellWidth - 8, 48), view.Definition.smallSize);
                    name.alignment = TextAnchor.UpperCenter; names.Add(name);
                }
            }
            for (int i = 0; i < icons.Count; i++) { icons[i].Set(weather.Forecast[i]); Loc.Set(names[i], ParkWeather.NameId(weather.Forecast[i])); }
            forecast.sizeDelta = new Vector2(width, rows * rowHeight);
            float yEffects = 186 + rows * rowHeight + 20;
            effects.text = WeatherReport.Effects(weather); effects.font = LocalizationFonts.For(view.Definition.font, effects.text);
            float effectHeight = Mathf.Max(140, Mathf.Ceil(effects.preferredHeight) + effects.fontSize);
            effects.rectTransform.anchoredPosition = new Vector2(0, -yEffects); effects.rectTransform.sizeDelta = new Vector2(width, effectHeight);
            Loc.Set(care, "weather.report.care"); care.rectTransform.anchoredPosition = new Vector2(0, -(yEffects + effectHeight + 28));
            care.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(90, Mathf.Ceil(care.preferredHeight) + care.fontSize));
            Scroll.content.sizeDelta = new Vector2(width, Mathf.Max(Scroll.viewport.rect.height, yEffects + effectHeight + 28 + care.rectTransform.rect.height + 8));
            view.UpdateScroll(Scroll, reset);
        }
    }
}
