using System;
using UnityEngine;
using UnityEngine.UI;

namespace Mythologicum
{
    public sealed partial class GameHudPresentation
    {
        public Button WeatherButton { get; private set; }
        private ParkWeather weather;
        private WeatherIconView weatherIcon;
        private int weatherSeconds = -1, weatherLanguage = -1;
        private WeatherKind shownWeather = (WeatherKind)(-1);
        private float BuildWeatherCounter(float x)
        {
            float width = Mathf.Max(32, Definition.weatherCounterWidth);
            metrics.sizeDelta = new Vector2(Mathf.Max(Definition.metricsWidth, x + width), metrics.sizeDelta.y);
            var cell = ManagementWidgets.Rect(metrics, "Current weather", new Vector2(x, 0), new Vector2(width, 40));
            var hit = cell.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.canvasRenderer.cullTransparentMesh = false; Ignore(hit);
            weatherIcon = WeatherIconView.Create(cell, "Weather symbol", new Rect((width - 30) * .5f, 4, 30, 30), Skin.palette.gold, WeatherKind.Sunny);
            WeatherButton = cell.gameObject.AddComponent<Button>(); WeatherButton.targetGraphic = hit;
            WeatherButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ExhibitionButtonSkin.Apply(WeatherButton, Skin, weatherIcon.GetComponentsInChildren<Graphic>(true));
            UIHoverTooltip.Attach(WeatherButton, "weather.report.title");
            return width;
        }
        public void ConfigureWeather(ParkWeather value, Action openReport)
        {
            weather = value;
            WeatherButton.onClick.AddListener(() => Navigate(openReport)); RefreshWeather();
        }
        private void RefreshWeather()
        {
            if (weather == null || WeatherButton == null) return;
            int seconds = (int)Math.Ceiling(weather.Remaining);
            if (seconds == weatherSeconds && shownWeather == weather.Current && weatherLanguage == Loc.Revision) return;
            weatherSeconds = seconds; weatherLanguage = Loc.Revision; shownWeather = weather.Current;
            weatherIcon.Set(shownWeather);
            UIHoverTooltip.Attach(WeatherButton, WeatherReport.Summary(weather));
        }
    }
}
