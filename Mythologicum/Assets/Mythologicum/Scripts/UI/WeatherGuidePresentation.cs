using UnityEngine;
using UnityEngine.UI;
namespace Mythologicum
{
    /// <summary>Weather handbook chapters use the shared section typography and retain all four weather symbols.</summary>
    public sealed class WeatherGuidePresentation
    {
        public ScrollRect Scroll => article.Scroll;
        private readonly DatabaseArticlePresentation article;
        private readonly Text introduction;
        private readonly WeatherIconView[] icons = new WeatherIconView[4];
        private readonly Text[] headings = new Text[4], descriptions = new Text[4];
        private static readonly string[] bodyIds = { "weather.guide.sunny", "weather.guide.rainy", "weather.guide.dry", "weather.guide.foggy" };
        public WeatherGuidePresentation(DatabaseScreen view)
        {
            article = new DatabaseArticlePresentation(view, "Weather encyclopedia article", view.Definition.handbookArticleRect);
            article.Heading("Weather overview heading", "ui.encyclopedia.creature.overview");
            introduction = article.Paragraph("Weather overview", "weather.guide.overview");
            for (int i = 0; i < icons.Length; i++)
            {
                int index = i;
                var iconRow = article.Custom("Weather guide symbol area " + i, width => {
                    ((RectTransform)icons[index].transform).anchoredPosition = new Vector2((width - 48) * .5f, 0); return 48; });
                icons[i] = WeatherIconView.Create(iconRow, "Weather guide icon " + i, new Rect(0, 0, 48, 48), view.Definition.gold, (WeatherKind)i);
                headings[i] = article.Heading("Weather guide heading " + i, ParkWeather.NameId((WeatherKind)i));
                descriptions[i] = article.Paragraph("Weather guide explanation " + i, bodyIds[i]);
            }
            SetVisible(false);
        }
        public void SetVisible(bool visible) => article.SetVisible(visible);
        public void Refresh(bool reset)
        {
            Loc.Set(introduction, "weather.guide.overview");
            for (int i = 0; i < icons.Length; i++) { icons[i].Set((WeatherKind)i); Loc.Set(headings[i], ParkWeather.NameId((WeatherKind)i)); Loc.Set(descriptions[i], bodyIds[i]); }
            article.Refresh(reset);
        }
    }
}
